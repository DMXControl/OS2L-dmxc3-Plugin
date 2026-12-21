using LumosProtobuf;
using Makaretu.Dns;
using org.dmxc.lumos.Kernel.Log;
using org.dmxc.lumos.Kernel.Plugin;
using Os2lPlugin.MessageFormats;
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using K = LumosLIB.Kernel.Log;

namespace Os2lPlugin
{
    public class Os2lPlugin : KernelPluginBase
    {
        private const string PLUGIN_ID = "{b43ef54b-0124-413a-b0eb-763fc936be4a}";
        private const int OS2L_PORT_MIN = 8010;
        private const int OS2L_PORT_MAX = 8060;

        private static readonly K.ILumosLog log = K.LumosLogger.getInstance<Os2lPlugin>();

        private static readonly K.ILumosLog seLog = new K.SingleExceptionDecorator(log)
        {
            ReLogCount = 10
        };

        private Os2lBeatNodeType _beatNodeType;

        private bool _shutdown;
        private TcpListener _server;
        private Thread _thread;
        private ServiceDiscovery _serviceDiscovery;

        public Os2lPlugin() : base(PLUGIN_ID, "OS2L Plugin")
        {
        }

        protected override void initializePlugin()
        {
        }

        protected override void startupPlugin()
        {
            log.Debug("Register the node type OS2L Beat");
            _beatNodeType = new Os2lBeatNodeType(this);

            _shutdown = false;

            // find unused port between OS2L_PORT_MIN and OS2L_PORT_MAX
            int port = OS2L_PORT_MIN;
            bool started = false;
            while (!started && port <= OS2L_PORT_MAX)
            {
                try
                {
                    _server = new TcpListener(IPAddress.Any, port);
                    _server.Start();
                    started = true;
                    log.Info("OS2L Server listens on port {0}", port);
                }
                catch (Exception)
                {
                    log.Info("Failed to listen on Port {0}", port);
                    port++;
                }
            }

            if (port > OS2L_PORT_MAX)
            {
                log.Warn("OS2L Server start failed!");
                return;
            }

            _thread = new Thread(Listen);
            _thread.Start();

            try
            {
                _serviceDiscovery = new ServiceDiscovery();
                var service = new ServiceProfile(Dns.GetHostName(), "_os2l._tcp", (ushort)port);
                _serviceDiscovery.Advertise(service);
            }
            catch (Exception e)
            {
                log.Warn("Zeroconf init failed: {0}", e.Message);
                KernelLogManager
                    .getInstance()
                    .sendUserNotification("OS2L Service could not be initialized!", ELogLevel.Warning);
            }
        }

        protected override void shutdownPlugin()
        {
            _shutdown = true;
            _serviceDiscovery?.Dispose();
            _server?.Stop();
            _thread?.Join();

            if (_beatNodeType is not null)
            {
                log.Debug("Unregister the node type OS2L Beat");
                _beatNodeType.Dispose();
                _beatNodeType = null;
            }
        }

        private void Listen()
        {
            try
            {
                while (!_shutdown)
                {
                    using var client = _server.AcceptTcpClient();
                    HandleClient(client);
                }
            }
            catch (Exception)
            {
                // _server.AcceptTcpClient() is a blocking call and throws an exception on _server.Stop()
            }
        }

        /// <summary>
        /// Handles the messages of the connected DJ software, until it closes the connection
        /// </summary>
        private void HandleClient(TcpClient client)
        {
            _beatNodeType?.SetConnected(true);
            try
            {
                var stream = client.GetStream();
                var buffer = new byte[1024];
                int bytesRead;
                while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) != 0)
                    HandleMessage(Encoding.ASCII.GetString(buffer, 0, bytesRead));
            }
            finally
            {
                _beatNodeType?.SetConnected(false);
            }
        }

        private void HandleMessage(string message)
        {
            try
            {
                // Other events like "button" and "command" are not supported yet
                if (GetEventName(message) == "beat")
                    _beatNodeType?.SetBeat(JsonSerializer.Deserialize<OS2LBeatMessage>(message));
            }
            catch (Exception e)
            {
                seLog.Warn(e.Message, e);
            }
        }

        /// <returns>The value of "evt", null if the message is no OS2L message</returns>
        private static string GetEventName(string message)
        {
            return (JsonNode.Parse(message) is JsonObject messageObject) && (messageObject["evt"] is JsonValue eventValue)
                && (eventValue.TryGetValue(out string eventName)) ? eventName : null;
        }
    }
}
