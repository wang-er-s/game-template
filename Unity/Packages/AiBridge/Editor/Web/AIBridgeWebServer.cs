using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using AIBridge.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;

namespace AIBridge.Editor
{
    /// <summary>
    /// AIBridge HTML 控制台的本地 HTTP 服务。
    /// 只绑定 127.0.0.1，托管 Editor/WebUI 静态页面，并提供命令查询/执行 API。
    /// 命令执行复用既有文件轮询链路（AIBridgeCache/commands + results）。
    /// 注意：本服务运行在后台线程，禁止在服务代码中调用 Unity API。
    /// </summary>
    public static class AIBridgeWebServer
    {
        private const int PollIntervalMs = 50;
        private const int ResultPollExtraMs = 5000;
        private const int MaxRequestBytes = 8 * 1024 * 1024;
        private const int MaxHeaderBytes = 64 * 1024;
        private const int PlayerHealthTimeoutMs = 3000;

        private static HttpServer _server;
        private static string _webRoot;

        public static bool IsRunning
        {
            get { return _server != null && _server.Running; }
        }

        public static int Port
        {
            get { return _server == null ? AIBridgeWebConsoleSettings.Port : _server.Port; }
        }

        public static string Url
        {
            get { return "http://127.0.0.1:" + Port; }
        }

        /// <summary>
        /// 启动服务（幂等）。必须在主线程调用。
        /// </summary>
        public static bool EnsureRunning()
        {
            if (IsRunning)
            {
                return true;
            }

            // 主线程预热只读路径，避免后台线程与主线程首次初始化竞态
            _webRoot = Path.Combine(AIBridge.PackageRoot, "Editor", "WebUI");
            var screenshotsDir = ScreenshotHelper.ScreenshotsDir;
            var bridgeDir = AIBridge.BridgeDirectory;

            var server = new HttpServer(AIBridgeWebConsoleSettings.Port, _webRoot, bridgeDir, screenshotsDir);
            if (!server.TryStart())
            {
                AIBridgeLogger.LogError("AIBridge Web Console failed to start on port " + server.Port
                    + ". The port may be in use. Change the port in Window/AIBridge settings.");
                return false;
            }

            _server = server;
            AIBridgeLogger.LogInfo("AIBridge Web Console listening on " + Url);
            return true;
        }

        public static void Stop()
        {
            if (_server != null)
            {
                _server.Dispose();
                _server = null;
            }
        }

        private sealed class HttpServer : IDisposable
        {
            private readonly int _port;
            private readonly string _webRoot;
            private readonly string _commandsDir;
            private readonly string _resultsDir;
            private readonly string _screenshotsDir;

            private TcpListener _listener;
            private Thread _thread;
            private volatile bool _running;

            public HttpServer(int port, string webRoot, string bridgeDir, string screenshotsDir)
            {
                _port = Math.Max(1024, Math.Min(65535, port));
                _webRoot = webRoot;
                _commandsDir = Path.Combine(bridgeDir, "commands");
                _resultsDir = Path.Combine(bridgeDir, "results");
                _screenshotsDir = screenshotsDir;
            }

            public bool Running
            {
                get { return _running; }
            }

            public int Port
            {
                get { return _port; }
            }

            public bool TryStart()
            {
                try
                {
                    _listener = new TcpListener(IPAddress.Loopback, _port);
                    _listener.Start();
                    _running = true;
                    _thread = new Thread(ListenLoop)
                    {
                        IsBackground = true,
                        Name = "AIBridgeWebConsoleHttp"
                    };
                    _thread.Start();
                    return true;
                }
                catch (Exception ex)
                {
                    AIBridgeLogger.LogError("AIBridge Web Console failed to listen on 127.0.0.1:" + _port + ": " + ex.Message);
                    _running = false;
                    try { if (_listener != null) _listener.Stop(); } catch { }
                    _listener = null;
                    return false;
                }
            }

            public void Dispose()
            {
                _running = false;
                try
                {
                    if (_listener != null)
                    {
                        _listener.Stop();
                    }
                }
                catch
                {
                }

                _listener = null;
            }

            private void ListenLoop()
            {
                while (_running)
                {
                    try
                    {
                        var client = _listener.AcceptTcpClient();
                        // 用独立线程处理连接：HandleExecute 会同步轮询结果（最长 55s），
                        // 若占用线程池线程会导致其他连接饿死
                        var thread = new Thread(state => HandleClient((TcpClient)state))
                        {
                            IsBackground = true,
                            Name = "AIBridgeWebConsoleConn"
                        };
                        thread.Start(client);
                    }
                    catch
                    {
                        if (_running)
                        {
                            Thread.Sleep(50);
                        }
                    }
                }
            }

            private void HandleClient(TcpClient client)
            {
                using (client)
                {
                    try
                    {
                        client.ReceiveTimeout = 10000;
                        client.SendTimeout = 300000;
                        var request = ReadHttpRequest(client.GetStream());
                        if (request == null)
                        {
                            return;
                        }

                        AIBridgeLogger.LogDebug("[WebServer] " + request.Method + " " + request.Path);
                        Route(client.GetStream(), request);
                        AIBridgeLogger.LogDebug("[WebServer] done " + request.Path);
                    }
                    catch (Exception ex)
                    {
                        AIBridgeLogger.LogError("[WebServer] handle failed: " + ex);
                        try
                        {
                            WriteJson(client.GetStream(), 500, new { error = "server_error: " + ex.Message });
                        }
                        catch
                        {
                        }
                    }
                }
            }

            private void Route(NetworkStream stream, HttpRequest request)
            {
                var path = request.Path;

                if (string.Equals(request.Method, "GET", StringComparison.OrdinalIgnoreCase))
                {
                    if (path == "/" || path == "/index.html")
                    {
                        ServeStaticFile(stream, "index.html", "text/html; charset=utf-8");
                        return;
                    }

                    if (path == "/style.css")
                    {
                        ServeStaticFile(stream, "style.css", "text/css; charset=utf-8");
                        return;
                    }

                    if (path == "/app.js")
                    {
                        ServeStaticFile(stream, "app.js", "application/javascript; charset=utf-8");
                        return;
                    }

                    if (path == "/api/health")
                    {
                        WriteJson(stream, 200, new
                        {
                            ready = true,
                            port = _port,
                            commands = CommandRegistry.GetAll().Count(),
                            version = "1.0.0"
                        });
                        return;
                    }

                    if (path == "/api/commands")
                    {
                        HandleCommands(stream);
                        return;
                    }

                    if (path == "/api/artifacts/info")
                    {
                        HandleArtifactInfo(stream, request.Query);
                        return;
                    }

                    if (path.StartsWith("/api/artifacts/", StringComparison.Ordinal))
                    {
                        HandleArtifact(stream, path.Substring("/api/artifacts/".Length));
                        return;
                    }

                    if (path == "/api/relay/artifact")
                    {
                        HandleRelayArtifact(stream, request.Query);
                        return;
                    }
                }
                else if (string.Equals(request.Method, "POST", StringComparison.OrdinalIgnoreCase))
                {
                    if (path == "/api/execute")
                    {
                        HandleExecute(stream, request.Body);
                        return;
                    }

                    if (path == "/api/player/health")
                    {
                        HandlePlayerHealth(stream, request.Body);
                        return;
                    }

                    if (path == "/api/relay/health")
                    {
                        HandleRelayHealth(stream, request.Body);
                        return;
                    }
                }

                WriteJson(stream, 404, new { error = "Not found: " + path });
            }

            private void HandleCommands(NetworkStream stream)
            {
                var groups = CommandRegistry.GetAll()
                    .Where(entry => entry.Attribute.ExposeToSkill)
                    .GroupBy(entry => entry.GetCategoryName())
                    .OrderBy(group => group.Key)
                    .Select(group => new
                    {
                        category = group.Key,
                        commands = group
                            .OrderBy(entry => entry.Name)
                            .Select(CreateCommandSummary)
                            .ToArray()
                    })
                    .ToArray();

                WriteJson(stream, 200, new { groups });
            }

            private object CreateCommandSummary(CommandEntry entry)
            {
                return new
                {
                    name = entry.Name,
                    category = entry.GetCategoryName(),
                    description = entry.Description,
                    example = entry.Example,
                    parameters = entry.Parameters.Select(parameter => new
                    {
                        name = parameter.Name,
                        type = entry.GetTypeName(parameter),
                        rawType = parameter.ParameterType.Name,
                        required = entry.IsRequired(parameter),
                        defaultValue = parameter.HasDefaultValue ? parameter.DefaultValue : null,
                        description = entry.GetParamDescription(parameter)
                    }).ToArray(),
                    supportedByPlayer = AIBridgeCommandRegistry.TryGet(entry.Name, out _),
                    isCodeExecute = string.Equals(entry.Name, "CodeExecuteCommand_Execute", StringComparison.Ordinal)
                };
            }

            private void HandleExecute(NetworkStream stream, string body)
            {
                ExecuteRequest executeRequest;
                try
                {
                    executeRequest = JsonConvert.DeserializeObject<ExecuteRequest>(body);
                }
                catch (Exception ex)
                {
                    WriteJson(stream, 400, new { error = "invalid_json: " + ex.Message });
                    return;
                }

                if (executeRequest == null || string.IsNullOrWhiteSpace(executeRequest.type))
                {
                    WriteJson(stream, 400, new { error = "missing_parameter: 'type' is required." });
                    return;
                }

                var id = Guid.NewGuid().ToString("N");
                var timeoutMs = Math.Max(1000, executeRequest.timeoutMs > 0 ? executeRequest.timeoutMs : 60000);

                var parameters = executeRequest.@params ?? new Dictionary<string, object>();
                if (executeRequest.relay != null && !string.IsNullOrWhiteSpace(executeRequest.relay.serverUrl))
                {
                    // 中继设备：附加 relay 参数，CommandWatcher 会走中继转发链路
                    parameters["relayServer"] = executeRequest.relay.serverUrl.TrimEnd('/');
                    parameters["relayDevice"] = executeRequest.relay.deviceId ?? "";
                    parameters["relayPassword"] = executeRequest.relay.password ?? "";
                }

                var request = new CommandRequest
                {
                    id = id,
                    type = executeRequest.type,
                    @params = parameters,
                    timeout = timeoutMs
                };

                EnsureDirectory(_commandsDir);
                EnsureDirectory(_resultsDir);

                var commandFile = Path.Combine(_commandsDir, id + ".json");
                var resultFile = Path.Combine(_resultsDir, id + ".json");

                try
                {
                    var json = JsonConvert.SerializeObject(request, Formatting.None);
                    File.WriteAllText(commandFile, json, new UTF8Encoding(false));
                }
                catch (Exception ex)
                {
                    WriteJson(stream, 500, new { error = "write_command_failed: " + ex.Message });
                    return;
                }

                var startedAt = DateTime.UtcNow;
                var deadline = startedAt.AddMilliseconds(timeoutMs + ResultPollExtraMs);
                while (DateTime.UtcNow < deadline)
                {
                    try
                    {
                        if (File.Exists(resultFile))
                        {
                            var resultJson = File.ReadAllText(resultFile, Encoding.UTF8);
                            try { File.Delete(resultFile); } catch { }
                            WriteRawJson(stream, 200, resultJson);
                            return;
                        }
                    }
                    catch (IOException)
                    {
                        // 结果文件可能仍在写入，稍后重试
                    }

                    Thread.Sleep(PollIntervalMs);
                }

                try { if (File.Exists(commandFile)) File.Delete(commandFile); } catch { }
                WriteJson(stream, 504, new { error = "timeout: no result after " + timeoutMs + "ms." });
            }

            private void HandlePlayerHealth(NetworkStream stream, string body)
            {
                PlayerHealthRequest healthRequest;
                try
                {
                    healthRequest = JsonConvert.DeserializeObject<PlayerHealthRequest>(body);
                }
                catch (Exception ex)
                {
                    WriteJson(stream, 400, new { error = "invalid_json: " + ex.Message });
                    return;
                }

                var url = healthRequest == null ? null : healthRequest.url;
                if (string.IsNullOrWhiteSpace(url))
                {
                    WriteJson(stream, 400, new { error = "missing_parameter: 'url' is required." });
                    return;
                }

                try
                {
                    var healthUrl = url.TrimEnd('/') + AIBridgeProtocol.HealthPath;
                    var request = (HttpWebRequest)WebRequest.Create(healthUrl);
                    request.Method = "GET";
                    request.Timeout = PlayerHealthTimeoutMs;
                    request.ReadWriteTimeout = PlayerHealthTimeoutMs;
                    request.Accept = "application/json";

                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    {
                        var healthJson = reader.ReadToEnd();
                        WriteJson(stream, 200, new
                        {
                            ok = (int)response.StatusCode == 200,
                            health = JsonConvert.DeserializeObject(healthJson)
                        });
                    }
                }
                catch (WebException ex)
                {
                    var status = ex.Response as HttpWebResponse;
                    WriteJson(stream, 200, new
                    {
                        ok = false,
                        error = status == null ? ex.Message : "HTTP " + (int)status.StatusCode + ": " + status.StatusDescription
                    });
                }
                catch (Exception ex)
                {
                    WriteJson(stream, 200, new { ok = false, error = ex.Message });
                }
            }

            private void HandleRelayHealth(NetworkStream stream, string body)
            {
                RelayExecuteRequest relayRequest;
                try
                {
                    relayRequest = JsonConvert.DeserializeObject<RelayExecuteRequest>(body);
                }
                catch (Exception ex)
                {
                    WriteJson(stream, 400, new { error = "invalid_json: " + ex.Message });
                    return;
                }

                if (relayRequest == null || string.IsNullOrWhiteSpace(relayRequest.serverUrl))
                {
                    WriteJson(stream, 400, new { error = "missing_parameter: 'serverUrl' is required." });
                    return;
                }

                try
                {
                    var devicesUrl = NormalizeRelayServer(relayRequest.serverUrl) + "/devices";
                    var request = (HttpWebRequest)WebRequest.Create(devicesUrl);
                    request.Method = "GET";
                    request.Timeout = PlayerHealthTimeoutMs;
                    request.ReadWriteTimeout = PlayerHealthTimeoutMs;
                    request.Accept = "application/json";

                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    {
                        var devicesJson = reader.ReadToEnd();
                        var devices = JObject.Parse(devicesJson);
                        var online = false;
                        var devicesArray = devices["devices"] as JArray;
                        if (devicesArray != null)
                        {
                            foreach (var device in devicesArray)
                            {
                                if (string.Equals((string)device["deviceId"], relayRequest.deviceId, StringComparison.Ordinal))
                                {
                                    online = device.Value<bool?>("online") == true;
                                    break;
                                }
                            }
                        }

                        WriteJson(stream, 200, new
                        {
                            ok = (int)response.StatusCode == 200,
                            online = online,
                            devices = devices["devices"]
                        });
                    }
                }
                catch (WebException ex)
                {
                    var status = ex.Response as HttpWebResponse;
                    WriteJson(stream, 200, new
                    {
                        ok = false,
                        error = status == null ? ex.Message : "HTTP " + (int)status.StatusCode + ": " + status.StatusDescription
                    });
                }
                catch (Exception ex)
                {
                    WriteJson(stream, 200, new { ok = false, error = ex.Message });
                }
            }

            private void HandleRelayArtifact(NetworkStream stream, string query)
            {
                var parameters = ParseQuery(query);
                string serverUrl;
                string file;
                parameters.TryGetValue("server", out serverUrl);
                parameters.TryGetValue("file", out file);
                if (string.IsNullOrWhiteSpace(serverUrl) || string.IsNullOrWhiteSpace(file))
                {
                    WriteJson(stream, 400, new { error = "missing_parameter: 'server' and 'file' are required." });
                    return;
                }

                try
                {
                    var artifactUrl = NormalizeRelayServer(serverUrl) + "/artifact?file=" + Uri.EscapeDataString(file);
                    var request = (HttpWebRequest)WebRequest.Create(artifactUrl);
                    request.Method = "GET";
                    request.Timeout = 15000;
                    request.ReadWriteTimeout = 15000;

                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var input = response.GetResponseStream())
                    {
                        var contentType = response.ContentType ?? "application/octet-stream";
                        var length = response.ContentLength;
                        var headers = Encoding.ASCII.GetBytes(
                            "HTTP/1.1 200 OK\r\n"
                            + "Content-Type: " + contentType + "\r\n"
                            + "Content-Length: " + length + "\r\n"
                            + "Connection: close\r\n\r\n");
                        stream.Write(headers, 0, headers.Length);
                        var buffer = new byte[64 * 1024];
                        int read;
                        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            stream.Write(buffer, 0, read);
                        }
                        stream.Flush();
                    }
                }
                catch (WebException)
                {
                    WriteJson(stream, 404, new { error = "relay artifact unavailable." });
                }
                catch (Exception ex)
                {
                    WriteJson(stream, 500, new { error = "relay artifact failed: " + ex.Message });
                }
            }

            private static Dictionary<string, string> ParseQuery(string query)
            {
                var result = new Dictionary<string, string>();
                if (string.IsNullOrEmpty(query))
                {
                    return result;
                }

                foreach (var pair in query.Split('&'))
                {
                    var index = pair.IndexOf('=');
                    if (index < 0)
                    {
                        continue;
                    }

                    var key = Uri.UnescapeDataString(pair.Substring(0, index));
                    var value = Uri.UnescapeDataString(pair.Substring(index + 1));
                    result[key] = value;
                }

                return result;
            }

            /// <summary>中继服务器地址规范化：缺协议时补 http://，去尾部斜杠。</summary>
            private static string NormalizeRelayServer(string serverUrl)
            {
                var url = (serverUrl ?? "").Trim().TrimEnd('/');
                if (!string.IsNullOrEmpty(url) && !url.StartsWith("http://") && !url.StartsWith("https://"))
                {
                    url = "http://" + url;
                }
                return url;
            }

            /// <summary>查询产物文件元信息（文件名/大小/修改时间），供前端图片格子展示。</summary>
            private void HandleArtifactInfo(NetworkStream stream, string query)
            {
                var parameters = ParseQuery(query ?? "");
                string file = null;
                if (!parameters.TryGetValue("file", out file) || string.IsNullOrEmpty(file))
                {
                    WriteJson(stream, 400, new { error = "missing_file" });
                    return;
                }

                string filename;
                try
                {
                    filename = Uri.UnescapeDataString(file);
                }
                catch (UriFormatException)
                {
                    WriteJson(stream, 400, new { error = "invalid_artifact_path" });
                    return;
                }

                var extension = Path.GetExtension(filename);
                if (string.IsNullOrEmpty(filename)
                    || !string.Equals(filename, Path.GetFileName(filename), StringComparison.Ordinal)
                    || filename.IndexOf('/') >= 0
                    || filename.IndexOf('\\') >= 0
                    || (!string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(extension, ".gif", StringComparison.OrdinalIgnoreCase)))
                {
                    WriteJson(stream, 404, new { error = "artifact_not_found" });
                    return;
                }

                var path = Path.Combine(_screenshotsDir, filename);
                try
                {
                    var fileInfo = new FileInfo(path);
                    if (!fileInfo.Exists)
                    {
                        WriteJson(stream, 404, new { error = "artifact_not_found" });
                        return;
                    }
                    WriteJson(stream, 200, new
                    {
                        ok = true,
                        name = fileInfo.Name,
                        size = fileInfo.Length,
                        modifiedUtc = fileInfo.LastWriteTimeUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
                    });
                }
                catch (IOException)
                {
                    WriteJson(stream, 404, new { error = "artifact_not_found" });
                }
            }


            private void HandleArtifact(NetworkStream stream, string encodedFilename)
            {
                string filename;
                try
                {
                    filename = Uri.UnescapeDataString(encodedFilename);
                }
                catch (UriFormatException)
                {
                    WriteJson(stream, 400, new { error = "invalid_artifact_path" });
                    return;
                }

                var extension = Path.GetExtension(filename);
                if (string.IsNullOrEmpty(filename)
                    || !string.Equals(filename, Path.GetFileName(filename), StringComparison.Ordinal)
                    || filename.IndexOf('/') >= 0
                    || filename.IndexOf('\\') >= 0
                    || (!string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(extension, ".gif", StringComparison.OrdinalIgnoreCase)))
                {
                    WriteJson(stream, 404, new { error = "artifact_not_found" });
                    return;
                }

                var path = Path.Combine(_screenshotsDir, filename);
                FileInfo file;
                try
                {
                    file = new FileInfo(path);
                    if (!file.Exists || file.Length < 0 || file.Length > AIBridgeProtocol.MaxArtifactBytes)
                    {
                        WriteJson(stream, 404, new { error = "artifact_not_found" });
                        return;
                    }
                }
                catch (IOException)
                {
                    WriteJson(stream, 404, new { error = "artifact_not_found" });
                    return;
                }

                var contentType = string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase)
                    ? "image/png"
                    : "image/gif";
                using (var fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var headers = Encoding.ASCII.GetBytes(
                        "HTTP/1.1 200 OK\r\n"
                        + "Content-Type: " + contentType + "\r\n"
                        + "Content-Length: " + fileStream.Length + "\r\n"
                        + "Connection: close\r\n\r\n");
                    stream.Write(headers, 0, headers.Length);
                    var buffer = new byte[64 * 1024];
                    long remaining = fileStream.Length;
                    while (remaining > 0)
                    {
                        var read = fileStream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                        if (read <= 0)
                        {
                            throw new EndOfStreamException("Unexpected end of artifact file.");
                        }

                        stream.Write(buffer, 0, read);
                        remaining -= read;
                    }

                    stream.Flush();
                }
            }

            private void ServeStaticFile(NetworkStream stream, string filename, string contentType)
            {
                var path = Path.Combine(_webRoot, filename);
                if (!File.Exists(path))
                {
                    WriteJson(stream, 404, new { error = "static file not found: " + filename });
                    return;
                }

                var bytes = File.ReadAllBytes(path);
                var headers = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 200 OK\r\n"
                    + "Content-Type: " + contentType + "\r\n"
                    + "Content-Length: " + bytes.Length + "\r\n"
                    + "Cache-Control: no-cache\r\n"
                    + "Connection: close\r\n\r\n");
                stream.Write(headers, 0, headers.Length);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
            }

            private static void EnsureDirectory(string dir)
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }

            private HttpRequest ReadHttpRequest(NetworkStream stream)
            {
                var headerBytes = new List<byte>();
                var matched = 0;
                var terminator = new byte[] { 13, 10, 13, 10 };
                while (headerBytes.Count < MaxHeaderBytes)
                {
                    var next = stream.ReadByte();
                    if (next < 0)
                    {
                        return null;
                    }

                    headerBytes.Add((byte)next);
                    matched = next == terminator[matched] ? matched + 1 : (next == terminator[0] ? 1 : 0);
                    if (matched == terminator.Length)
                    {
                        break;
                    }
                }

                if (matched != terminator.Length)
                {
                    throw new InvalidOperationException("HTTP request headers are too large.");
                }

                var headerText = Encoding.ASCII.GetString(headerBytes.ToArray());
                var lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                var requestLine = lines[0].Split(' ');
                if (requestLine.Length < 2)
                {
                    throw new InvalidOperationException("Invalid HTTP request line.");
                }

                var contentLength = 0;
                for (var i = 1; i < lines.Length; i++)
                {
                    const string ContentLengthHeader = "Content-Length:";
                    if (lines[i].StartsWith(ContentLengthHeader, StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(lines[i].Substring(ContentLengthHeader.Length).Trim(), out contentLength);
                    }
                }

                // 客户端可能带 Expect: 100-continue 等待确认后才发送 body，必须先行响应
                for (var i = 1; i < lines.Length; i++)
                {
                    const string ExpectHeader = "Expect:";
                    if (lines[i].StartsWith(ExpectHeader, StringComparison.OrdinalIgnoreCase)
                        && lines[i].IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var continueBytes = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                        stream.Write(continueBytes, 0, continueBytes.Length);
                        stream.Flush();
                        break;
                    }
                }

                if (contentLength < 0 || contentLength > MaxRequestBytes)
                {
                    throw new InvalidOperationException("HTTP request body is too large.");
                }

                var body = new byte[contentLength];
                var offset = 0;
                while (offset < body.Length)
                {
                    var read = stream.Read(body, offset, body.Length - offset);
                    if (read <= 0)
                    {
                        throw new InvalidOperationException("Unexpected end of HTTP request body.");
                    }

                    offset += read;
                }

                return new HttpRequest
                {
                    Method = requestLine[0],
                    Path = requestLine[1].Split('?')[0],
                    Query = requestLine[1].IndexOf('?') >= 0
                        ? requestLine[1].Substring(requestLine[1].IndexOf('?') + 1)
                        : "",
                    Body = Encoding.UTF8.GetString(body)
                };
            }

            private static void WriteJson(NetworkStream stream, int statusCode, object value)
            {
                WriteRawJson(stream, statusCode, JsonConvert.SerializeObject(value));
            }

            private static void WriteRawJson(NetworkStream stream, int statusCode, string json)
            {
                var body = Encoding.UTF8.GetBytes(json);
                var reason = statusCode == 200 ? "OK" : "Error";
                var headers = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 " + statusCode + " " + reason + "\r\n"
                    + "Content-Type: application/json; charset=utf-8\r\n"
                    + "Content-Length: " + body.Length + "\r\n"
                    + "Connection: close\r\n\r\n");
                stream.Write(headers, 0, headers.Length);
                stream.Write(body, 0, body.Length);
                stream.Flush();
            }

            private sealed class HttpRequest
            {
                public string Method;
                public string Path;
                public string Query;
                public string Body;
            }

            private sealed class ExecuteRequest
            {
                public string type;
                public Dictionary<string, object> @params;
                public int timeoutMs;
                public RelayExecuteRequest relay;
            }

            private sealed class RelayExecuteRequest
            {
                public string serverUrl;
                public string deviceId;
                public string password;
            }

            private sealed class PlayerHealthRequest
            {
                public string url;
            }
        }
    }
}
