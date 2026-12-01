using System;
using System.IO;
using System.Reflection;
using System.Xml.Serialization;

namespace RegressionTestTool
{
    internal sealed class RvClient : IDisposable
    {
        private readonly ToolConfig _config;
        private Assembly _rvAssembly;
        private object _transport;
        private Type _messageType;
        private bool _environmentOpened;

        public RvClient(ToolConfig config)
        {
            _config = config;
        }

        public string SendXml(string xmlText, bool waitReply)
        {
            EnsureReady();
            string messageName = ReadMessageName(xmlText);

            var message = Activator.CreateInstance(_messageType);
            _messageType.GetProperty("SendSubject").SetValue(message, _config.Mes2R2RTargetSubject, null);
            string fieldName = string.Equals(messageName, "R2R_REQ_PARAMDATA", StringComparison.OrdinalIgnoreCase)
                || string.Equals(messageName, "R2R_REQ_PARADATA", StringComparison.OrdinalIgnoreCase)
                ? "xmlData"
                : "DATA";

            _messageType.GetMethod("AddField", new[] { typeof(string), typeof(string) })
                .Invoke(message, new object[] { fieldName, xmlText });

            if (!string.IsNullOrWhiteSpace(_config.Mes2R2RListenSubject))
            {
                _messageType.GetProperty("ReplySubject").SetValue(message, _config.Mes2R2RListenSubject, null);
            }

            var transportType = _transport.GetType();
            if (!waitReply)
            {
                transportType.GetMethod("Send", new[] { _messageType }).Invoke(_transport, new[] { message });
                return "SentWithoutReply";
            }

            var reply = transportType.GetMethod("SendRequest", new[] { _messageType, typeof(double) })
                .Invoke(_transport, new object[] { message, (double)_config.RvReplyTimeoutSeconds });

            if (reply == null)
            {
                throw new TimeoutException(string.Format("等待 RV 回执超时（{0}s）。", _config.RvReplyTimeoutSeconds));
            }

            var getField = _messageType.GetMethod("GetField", new[] { typeof(string) });
            string[] candidates = { "xmlData", "DATA", "Data" };
            foreach (string candidateField in candidates)
            {
                try
                {
                    var value = getField.Invoke(reply, new object[] { candidateField }) as string;
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        return value;
                    }
                }
                catch
                {
                }
            }

            return reply.ToString();
        }

        private static string ReadMessageName(string xmlText)
        {
            var serializer = new XmlSerializer(typeof(RvMessageModel));
            using (var reader = new StringReader(xmlText))
            {
                var model = (RvMessageModel)serializer.Deserialize(reader);
                return model != null && model.Header != null ? model.Header.MessageName : string.Empty;
            }
        }

        private void EnsureReady()
        {
            if (_transport != null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(_config.RvService) ||
                string.IsNullOrWhiteSpace(_config.RvNetwork) ||
                string.IsNullOrWhiteSpace(_config.RvDaemon) ||
                string.IsNullOrWhiteSpace(_config.Mes2R2RTargetSubject))
            {
                throw new InvalidOperationException("RV 配置不完整。请检查 RvService/RvNetwork/RvDaemon/Mes2R2RTargetSubject。");
            }

            string dllPath = _config.RvDllPath;
            if (!string.IsNullOrWhiteSpace(dllPath) && !File.Exists(dllPath))
            {
                throw new FileNotFoundException("未找到 TIBCO.Rendezvous.dll", dllPath);
            }

            _rvAssembly = string.IsNullOrWhiteSpace(dllPath)
                ? Assembly.Load("TIBCO.Rendezvous")
                : Assembly.LoadFrom(dllPath);

            Type envType = _rvAssembly.GetType("TIBCO.Rendezvous.Environment", true);
            envType.GetMethod("Open", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            _environmentOpened = true;

            Type transportType = _rvAssembly.GetType("TIBCO.Rendezvous.NetTransport", true);
            _messageType = _rvAssembly.GetType("TIBCO.Rendezvous.Message", true);
            _transport = Activator.CreateInstance(transportType, _config.RvService, _config.RvNetwork, _config.RvDaemon);
        }

        public void Dispose()
        {
            if (_transport != null)
            {
                try
                {
                    _transport.GetType().GetMethod("Destroy").Invoke(_transport, null);
                }
                catch
                {
                }
            }

            if (_environmentOpened)
            {
                try
                {
                    if (_rvAssembly != null)
                    {
                        Type type = _rvAssembly.GetType("TIBCO.Rendezvous.Environment");
                        type.GetMethod("Close", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
                    }
                }
                catch
                {
                }
            }
        }
    }
}
