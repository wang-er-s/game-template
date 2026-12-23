using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AIBridge.Runtime
{
    /// <summary>
    /// 中继客户端状态。
    /// </summary>
    public enum RelayStatus
    {
        Disconnected,
        Connecting,
        Connected,
        Error
    }

    /// <summary>
    /// 中继客户端：手机（Player）通过公网中继服务器与 Web 控制台通信。
    /// 后台线程长轮询服务器取命令，请求原文塞进 AIBridgeBridge 队列执行，结果回传。
    /// 与局域网 HttpServer 并存，互不影响。
    ///
    /// 用法（由调用方在合适时机调用，如游戏内控制台命令）：
    ///   AIBridgeRelayClient.Connect("http://1.2.3.4:8080", "myPhone", "secret");
    ///   AIBridgeRelayClient.Disconnect();
    /// 状态通过 AIBridgeRelayClient.Status / StatusChanged 事件观察（事件可能来自后台线程）。
    /// </summary>
    public static class AIBridgeRelayClient
    {
        private const int PollTimeoutMs = 35000; // 服务器长轮询挂起 25s，客户端超时需更大
        private const int RegisterTimeoutMs = 8000;
        private const int ResultTimeoutMs = 15000;
        private const int MaxConsecutiveFailures = 3;

        private static readonly object SyncRoot = new object();
        private static Thread _thread;
        private static volatile bool _running;
        private static volatile RelayStatus _status = RelayStatus.Disconnected;
        private static volatile string _lastError = "";
        private static string _serverUrl;
        private static string _deviceId;
        private static string _password;
        private static HttpWebRequest _activePollRequest;

        /// <summary>Player 截图目录（主线程在 AIBridgeBridge.Awake 时注入，后台线程只读）。</summary>
        public static string ScreenshotDirectory { get; set; } = "";

        public static RelayStatus Status { get { return _status; } }

        /// <summary>当前连接的服务器地址（未连接时为空）。</summary>
        public static string ServerUrl { get { return _serverUrl; } }

        /// <summary>当前连接的设备名（未连接时为空）。</summary>
        public static string DeviceId { get { return _deviceId; } }

        /// <summary>当前连接的设备密码（未连接时为空）。</summary>
        public static string Password { get { return _password; } }

        public static string LastError { get { return _lastError; } }

        /// <summary>状态变化事件。可能从后台线程触发，订阅方自行处理线程切换。</summary>
        public static event Action<RelayStatus> StatusChanged;

        /// <summary>
        /// 连接中继服务器并开始长轮询。重复调用会先断开旧连接。
        /// </summary>
        public static void Connect(string serverUrl, string deviceId, string password)
        {
            if (string.IsNullOrWhiteSpace(serverUrl) || string.IsNullOrWhiteSpace(deviceId))
            {
                throw new ArgumentException("serverUrl and deviceId are required.");
            }

            lock (SyncRoot)
            {
                if (_running)
                {
                    StopInternal();
                }

                _serverUrl = serverUrl.TrimEnd('/');
                _deviceId = deviceId;
                _password = password ?? "";
                _running = true;
                _thread = new Thread(PollLoop)
                {
                    IsBackground = true,
                    Name = "AIBridgeRelayClient"
                };
                _thread.Start();
            }
        }

        /// <summary>断开中继连接（幂等）。</summary>
        public static void Disconnect()
        {
            lock (SyncRoot)
            {
                StopInternal();
            }
        }

        private static void StopInternal()
        {
            _running = false;
            var poll = _activePollRequest;
            _activePollRequest = null;
            if (poll != null)
            {
                try { poll.Abort(); } catch { /* ignore */ }
            }

            var thread = _thread;
            _thread = null;
            if (thread != null && thread != Thread.CurrentThread)
            {
                thread.Join(3000);
            }

            SetStatus(RelayStatus.Disconnected);
            _serverUrl = null;
            _deviceId = null;
            _password = null;
        }

        private static void SetStatus(RelayStatus status)
        {
            if (_status == status)
            {
                return;
            }

            _status = status;
            var handler = StatusChanged;
            if (handler != null)
            {
                try { handler(status); } catch { /* 订阅方异常不影响中继线程 */ }
            }
        }

        private static void PollLoop()
        {
            var failCount = 0;
            while (_running)
            {
                try
                {
                    if (!Register())
                    {
                        failCount++;
                        _lastError = "注册失败（服务器不可达或密码错误）";
                        SetStatus(RelayStatus.Error);
                        DelayBackoff(failCount);
                        continue;
                    }

                    failCount = 0;
                    _lastError = "";
                    SetStatus(RelayStatus.Connected);

                    while (_running)
                    {
                        try
                        {
                            if (!PollOnce())
                            {
                                failCount++;
                                if (failCount >= MaxConsecutiveFailures)
                                {
                                    _lastError = "连续轮询失败，正在重连…";
                                    SetStatus(RelayStatus.Error);
                                }

                                DelayBackoff(failCount);
                                break; // 回到 register 重新建立会话
                            }

                            failCount = 0;
                            if (_status == RelayStatus.Error)
                            {
                                SetStatus(RelayStatus.Connected);
                            }
                        }
                        catch (Exception ex)
                        {
                            failCount++;
                            _lastError = "轮询异常: " + ex.Message;
                            SetStatus(RelayStatus.Error);
                            DelayBackoff(failCount);
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    failCount++;
                    _lastError = "中继异常: " + ex.Message;
                    SetStatus(RelayStatus.Error);
                    DelayBackoff(failCount);
                }
            }

            _status = RelayStatus.Disconnected;
        }

        private static void DelayBackoff(int failCount)
        {
            if (!_running)
            {
                return;
            }

            int delayMs;
            switch (failCount)
            {
                case 1: delayMs = 1000; break;
                case 2: delayMs = 2000; break;
                case 3: delayMs = 5000; break;
                default: delayMs = 10000; break;
            }

            var end = Environment.TickCount + delayMs;
            while (_running && Environment.TickCount < end)
            {
                Thread.Sleep(100);
            }
        }

        // ---------- HTTP ----------

        private static string BaseUrl
        {
            get { return _serverUrl; }
        }

        private static bool Register()
        {
            var body = JsonConvert.SerializeObject(new
            {
                deviceId = _deviceId,
                password = _password
            });
            var result = PostJson(BaseUrl + "/register", body, RegisterTimeoutMs);
            if (result.code != 200)
            {
                return false;
            }

            return IsOk(result.body);
        }

        /// <summary>轮询一次。返回 true 表示网络层成功（无论有无命令）。</summary>
        private static bool PollOnce()
        {
            var url = BaseUrl + "/poll?deviceId=" + Uri.EscapeDataString(_deviceId)
                + "&password=" + Uri.EscapeDataString(_password);

            HttpWebRequest request = null;
            try
            {
                request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "GET";
                request.Timeout = PollTimeoutMs;
                request.ReadWriteTimeout = PollTimeoutMs;
                request.KeepAlive = false;
                _activePollRequest = request;

                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    var json = reader.ReadToEnd();
                    _activePollRequest = null;
                    if ((int)response.StatusCode != 200)
                    {
                        return false;
                    }

                    HandlePollPayload(json);
                    return true;
                }
            }
            catch (WebException)
            {
                _activePollRequest = null;
                return false;
            }
            finally
            {
                if (ReferenceEquals(_activePollRequest, request))
                {
                    _activePollRequest = null;
                }
            }
        }

        private static void HandlePollPayload(string json)
        {
            var obj = JsonConvert.DeserializeObject<RelayPollResponse>(json);
            if (obj == null || string.IsNullOrEmpty(obj.commandId) || string.IsNullOrEmpty(obj.payload))
            {
                return;
            }

            string resultJson;
            try
            {
                resultJson = ExecuteRequest(obj.payload);
            }
            catch (Exception ex)
            {
                resultJson = JsonConvert.SerializeObject(new AIBridgeSelfResult
                {
                    id = null,
                    action = null,
                    success = false,
                    errorCode = "relay_error",
                    errorMessage = "中继执行异常: " + ex.Message
                });
            }

            var resultBody = JsonConvert.SerializeObject(new
            {
                deviceId = _deviceId,
                commandId = obj.commandId,
                payload = resultJson
            });
            // 先上传产物（截图等）再回传结果，否则浏览器拿到结果时文件尚未就绪
            TryUploadArtifact(resultJson);
            PostJson(BaseUrl + "/result", resultBody, ResultTimeoutMs);
        }

        /// <summary>把请求原文塞进 bridge 队列执行并返回结果 JSON。</summary>
        private static string ExecuteRequest(string payload)
        {
            var bridge = AIBridgeBridge.Instance;
            if (bridge == null)
            {
                return JsonConvert.SerializeObject(new AIBridgeSelfResult
                {
                    success = false,
                    errorCode = "bridge_unavailable",
                    errorMessage = "AIBridgeBridge not initialized."
                });
            }

            var action = ReadAction(payload);
            if (string.Equals(action, AIBridgeProtocol.CommandExecuteAction, StringComparison.Ordinal))
            {
                var request = JsonConvert.DeserializeObject<AIBridgeSelfCommandExecuteRequest>(payload);
                AIBridgeBridge.PendingCommand pending;
                string error;
                if (!bridge.Enqueue(request, out pending, out error))
                {
                    return JsonConvert.SerializeObject(new AIBridgeSelfResult
                    {
                        id = request == null ? null : request.id,
                        action = request == null ? null : request.action,
                        success = false,
                        errorCode = "bridge_unavailable",
                        errorMessage = error
                    });
                }

                var timeout = request == null ? 0 : AIBridgeProtocol.NormalizeTimeoutMs(request.timeoutMs);
                if (!pending.Wait(timeout))
                {
                    pending.Complete(new AIBridgeSelfResult
                    {
                        id = request == null ? null : request.id,
                        action = request == null ? null : request.action,
                        success = false,
                        errorCode = "request_timeout",
                        errorMessage = "Timed out waiting for Runtime command execution."
                    });
                }

                return JsonConvert.SerializeObject(pending.Result);
            }

            if (string.Equals(action, AIBridgeProtocol.CodeExecuteAction, StringComparison.Ordinal))
            {
                var request = JsonConvert.DeserializeObject<AIBridgeSelfCodeExecuteRequest>(payload);
                AIBridgeBridge.PendingCommand pending;
                string error;
                if (!bridge.Enqueue(request, out pending, out error))
                {
                    return JsonConvert.SerializeObject(new AIBridgeSelfResult
                    {
                        id = request == null ? null : request.id,
                        action = request == null ? null : request.action,
                        success = false,
                        errorCode = "bridge_unavailable",
                        errorMessage = error
                    });
                }

                var timeout = request == null ? 0 : AIBridgeProtocol.NormalizeTimeoutMs(request.timeoutMs);
                if (!pending.Wait(timeout))
                {
                    pending.Complete(new AIBridgeSelfResult
                    {
                        id = request == null ? null : request.id,
                        action = request == null ? null : request.action,
                        success = false,
                        errorCode = "request_timeout",
                        errorMessage = "Timed out waiting for Runtime code execution."
                    });
                }

                return JsonConvert.SerializeObject(pending.Result);
            }

            return JsonConvert.SerializeObject(new AIBridgeSelfResult
            {
                success = false,
                errorCode = "unknown_action",
                errorMessage = "Unknown action: " + (action ?? "null")
            });
        }

        private static string ReadAction(string payload)
        {
            try
            {
                using (var reader = new JsonTextReader(new StringReader(payload)))
                {
                    while (reader.Read())
                    {
                        if (reader.TokenType == JsonToken.PropertyName
                            && string.Equals((string)reader.Value, "action", StringComparison.Ordinal))
                        {
                            reader.Read();
                            return reader.Value as string;
                        }
                    }
                }
            }
            catch
            {
                // fallthrough
            }

            return null;
        }

        /// <summary>结果含 Player 截图 downloadPath 时上传到服务器供 Web 预览。失败静默。</summary>
        private static void TryUploadArtifact(string resultJson)
        {
            if (string.IsNullOrEmpty(ScreenshotDirectory) || string.IsNullOrEmpty(resultJson))
            {
                return;
            }

            string filename = null;
            try
            {
                var obj = JObject.Parse(resultJson);
                var resultToken = obj["result"];
                var downloadPath = resultToken == null ? null : (string)resultToken["downloadPath"];
                if (string.IsNullOrEmpty(downloadPath)
                    || !downloadPath.StartsWith(AIBridgeProtocol.ArtifactPathPrefix, StringComparison.Ordinal))
                {
                    return;
                }

                filename = Uri.UnescapeDataString(downloadPath.Substring(AIBridgeProtocol.ArtifactPathPrefix.Length));
                var localPath = Path.Combine(ScreenshotDirectory, filename);
                if (!File.Exists(localPath))
                {
                    return;
                }

                var bytes = File.ReadAllBytes(localPath);
                var body = JsonConvert.SerializeObject(new
                {
                    deviceId = _deviceId,
                    file = filename,
                    bytes = Convert.ToBase64String(bytes)
                });
                PostJson(BaseUrl + "/artifact", body, ResultTimeoutMs);
            }
            catch
            {
                // 截图中转失败不影响命令结果回传
            }
        }

        private static bool IsOk(string response)
        {
            try
            {
                var obj = JObject.Parse(response);
                return obj != null && obj.Value<bool?>("ok") == true;
            }
            catch
            {
                return false;
            }
        }

        private sealed class RelayHttpResponse
        {
            public int code;
            public string body;
        }

        private static RelayHttpResponse PostJson(string url, string jsonBody, int timeoutMs)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "POST";
            request.ContentType = "application/json; charset=utf-8";
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;
            request.KeepAlive = false;
            var bytes = Encoding.UTF8.GetBytes(jsonBody);
            using (var stream = request.GetRequestStream())
            {
                stream.Write(bytes, 0, bytes.Length);
            }

            using (var response = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                return new RelayHttpResponse { code = (int)response.StatusCode, body = reader.ReadToEnd() };
            }
        }

        private sealed class RelayPollResponse
        {
            public bool ok;
            public string commandId;
            public string payload;
        }
    }
}
