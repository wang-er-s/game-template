using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using AIBridge.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;
using UnityEngine;

namespace AIBridge.Editor
{
    internal static class RuntimeCodeExecuteClient
    {
        /// <summary>中继目标（非空时经公网中继服务器转发，而非直连手机）。</summary>
        internal sealed class RelayTarget
        {
            public readonly string ServerUrl;
            public readonly string DeviceId;
            public readonly string Password;

            public RelayTarget(string serverUrl, string deviceId, string password)
            {
                var url = serverUrl.TrimEnd('/');
                if (!string.IsNullOrEmpty(url) && !url.StartsWith("http://") && !url.StartsWith("https://"))
                {
                    url = "http://" + url;
                }
                ServerUrl = url;
                DeviceId = deviceId;
                Password = password ?? "";
            }
        }

        public static IEnumerator Execute(
            string baseUrl,
            byte[] assemblyBytes,
            string entryType,
            string methodName,
            int timeoutMs,
            Action<bool, object, string> onCompleted,
            RelayTarget relay = null)
        {
            timeoutMs = AIBridgeProtocol.NormalizeTimeoutMs(timeoutMs);
            var requestBody = new AIBridgeSelfCodeExecuteRequest
            {
                id = Guid.NewGuid().ToString("N"),
                action = AIBridgeProtocol.CodeExecuteAction,
                assemblyBase64 = Convert.ToBase64String(assemblyBytes),
                sha256 = AIBridgeProtocol.ComputeSha256(assemblyBytes),
                entryType = entryType,
                methodName = methodName,
                riskAccepted = true,
                timeoutMs = timeoutMs
            };

            var post = relay != null
                ? RelayPost(relay, requestBody, timeoutMs, onCompleted)
                : Post(
                    baseUrl,
                    AIBridgeProtocol.CodeExecutePath,
                    requestBody,
                    timeoutMs,
                    onCompleted);
            try
            {
                while (post.MoveNext())
                {
                    yield return post.Current;
                }
            }
            finally
            {
                var disposable = post as IDisposable;
                if (disposable != null)
                {
                    disposable.Dispose();
                }
            }
        }

        public static IEnumerator ExecuteCommand(
            string baseUrl,
            string command,
            Dictionary<string, object> parameters,
            int timeoutMs,
            RelayTarget relay = null)
        {
            timeoutMs = AIBridgeProtocol.NormalizeTimeoutMs(timeoutMs);
            var success = false;
            object result = null;
            string error = null;
            var requestBody = new AIBridgeSelfCommandExecuteRequest
            {
                id = Guid.NewGuid().ToString("N"),
                action = AIBridgeProtocol.CommandExecuteAction,
                type = command,
                parameters = parameters ?? new Dictionary<string, object>(),
                timeoutMs = timeoutMs
            };

            var post = relay != null
                ? RelayPost(relay, requestBody, timeoutMs,
                    (completedSuccessfully, responseResult, executeError) =>
                    {
                        success = completedSuccessfully;
                        result = responseResult;
                        error = executeError;
                    })
                : Post(
                    baseUrl,
                    AIBridgeProtocol.CommandExecutePath,
                    requestBody,
                    timeoutMs,
                    (completedSuccessfully, responseResult, executeError) =>
                    {
                        success = completedSuccessfully;
                        result = responseResult;
                        error = executeError;
                    });
            try
            {
                while (post.MoveNext())
                {
                    yield return post.Current;
                }
            }
            finally
            {
                var disposable = post as IDisposable;
                if (disposable != null)
                {
                    disposable.Dispose();
                }
            }

            if (!success)
            {
                var commandError = "Player command '" + command + "' failed:\n"
                    + (error ?? "Unknown Runtime error.");
                if (result == null)
                {
                    yield return CommandResult.Failure(commandError);
                }
                else
                {
                    yield return CommandResult.Failure(commandError, new
                    {
                        target = "player",
                        runtimeUrl = baseUrl,
                        command,
                        result
                    });
                }
                yield break;
            }

            var resultObject = result as JObject;
            var downloadPath = resultObject == null
                ? null
                : resultObject.Value<string>("downloadPath");
            var downloadUrl = string.IsNullOrEmpty(downloadPath) || relay != null
                ? null
                : baseUrl.TrimEnd('/') + downloadPath;
            yield return CommandResult.Success(new
            {
                target = "player",
                runtimeUrl = baseUrl,
                command,
                downloadUrl,
                result
            });
        }

        private static IEnumerator Post(
            string baseUrl,
            string path,
            object requestBody,
            int timeoutMs,
            Action<bool, object, string> onCompleted)
        {
            timeoutMs = AIBridgeProtocol.NormalizeTimeoutMs(timeoutMs);
            Uri parsedUrl;
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out parsedUrl)
                || !string.Equals(parsedUrl.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            {
                onCompleted(false, null, "Runtime URL must be an absolute http:// URL.");
                yield break;
            }

            var body = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(requestBody));
            var url = baseUrl.TrimEnd('/') + path;
            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = Math.Max(1, (int)Math.Ceiling(timeoutMs / 1000d) + 2);

                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    yield return null;
                }

                if (request.result == UnityWebRequest.Result.ConnectionError
                    || request.result == UnityWebRequest.Result.DataProcessingError)
                {
                    onCompleted(false, null, "Runtime request failed: " + request.error);
                    yield break;
                }

                try
                {
                    var response = JObject.Parse(request.downloadHandler.text);
                    var success = response.Value<bool?>("success") == true;
                    var error = response.Value<string>("errorMessage");
                    var errorCode = response.Value<string>("errorCode");
                    if (!string.IsNullOrEmpty(errorCode))
                    {
                        error = errorCode + ": " + (error ?? "Runtime request failed.");
                    }
                    var dataToken = response["result"];
                    var data = dataToken == null || dataToken.Type == JTokenType.Null
                        ? null
                        : dataToken.ToObject<object>();
                    if (!success && string.IsNullOrEmpty(error))
                    {
                        error = "Runtime request returned success=false without an error message.";
                    }
                    onCompleted(success, data, error);
                }
                catch (Exception ex)
                {
                    var prefix = request.result == UnityWebRequest.Result.ProtocolError
                        ? "Runtime HTTP error: " + request.error + ". "
                        : string.Empty;
                    onCompleted(false, null, prefix + "Invalid Runtime response: " + ex.Message);
                }
            }
        }

        /// <summary>经中继服务器转发：POST /command 后轮询 /result，直至结果或超时。</summary>
        private static IEnumerator RelayPost(
            RelayTarget relay,
            object requestBody,
            int timeoutMs,
            Action<bool, object, string> onCompleted)
        {
            var payload = JsonConvert.SerializeObject(requestBody);
            var commandId = Guid.NewGuid().ToString("N");
            var commandBody = JsonConvert.SerializeObject(new
            {
                deviceId = relay.DeviceId,
                password = relay.Password,
                commandId,
                payload
            });

            var sendOk = false;
            var sendError = "";
            yield return UnityPostJson(
                relay.ServerUrl + "/command",
                commandBody,
                10000,
                (ok, err) =>
                {
                    sendOk = ok;
                    sendError = err;
                });
            if (!sendOk)
            {
                onCompleted(false, null, "Relay command send failed: " + sendError);
                yield break;
            }

            var deadline = Time.realtimeSinceStartup + (timeoutMs / 1000f) + 5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                var pollOk = false;
                var pollText = "";
                yield return UnityGetText(
                    relay.ServerUrl + "/result?commandId=" + commandId,
                    8000,
                    (ok, text, err) =>
                    {
                        pollOk = ok;
                        pollText = text;
                    });
                if (pollOk)
                {
                    var resultPayload = ParsePayload(pollText);
                    if (!string.IsNullOrEmpty(resultPayload))
                    {
                        try
                        {
                            var result = JObject.Parse(resultPayload);
                            var success = result.Value<bool?>("success") == true;
                            var error = result.Value<string>("errorMessage");
                            var errorCode = result.Value<string>("errorCode");
                            if (!string.IsNullOrEmpty(errorCode))
                            {
                                error = errorCode + ": " + (error ?? "Relay execution failed.");
                            }
                            var dataToken = result["result"];
                            var data = dataToken == null || dataToken.Type == JTokenType.Null
                                ? null
                                : dataToken.ToObject<object>();
                            if (!success && string.IsNullOrEmpty(error))
                            {
                                error = "Relay execution returned success=false without an error message.";
                            }
                            onCompleted(success, data, error);
                        }
                        catch (Exception ex)
                        {
                            onCompleted(false, null, "Invalid relay result payload: " + ex.Message);
                        }
                        yield break;
                    }
                }

                yield return new WaitForSeconds(0.5f);
            }

            onCompleted(false, null, "Relay command timed out waiting for result.");
        }

        private static string ParsePayload(string responseText)
        {
            try
            {
                var obj = JObject.Parse(responseText);
                return obj.Value<string>("payload");
            }
            catch
            {
                return null;
            }
        }

        private static IEnumerator UnityPostJson(
            string url,
            string jsonBody,
            int timeoutMs,
            Action<bool, string> onCompleted)
        {
            var body = Encoding.UTF8.GetBytes(jsonBody);
            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = Math.Max(1, (int)Math.Ceiling(timeoutMs / 1000d) + 2);
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    yield return null;
                }
                if (request.result == UnityWebRequest.Result.ConnectionError
                    || request.result == UnityWebRequest.Result.DataProcessingError)
                {
                    onCompleted(false, "Relay request failed: " + request.error);
                    yield break;
                }
                onCompleted(true, request.downloadHandler.text);
            }
        }

        private static IEnumerator UnityGetText(
            string url,
            int timeoutMs,
            Action<bool, string, string> onCompleted)
        {
            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = Math.Max(1, (int)Math.Ceiling(timeoutMs / 1000d) + 2);
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    yield return null;
                }
                if (request.result == UnityWebRequest.Result.ConnectionError
                    || request.result == UnityWebRequest.Result.DataProcessingError)
                {
                    onCompleted(false, null, "Relay poll failed: " + request.error);
                    yield break;
                }
                onCompleted(true, request.downloadHandler.text, null);
            }
        }
    }
}
