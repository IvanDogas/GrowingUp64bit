using System.Data;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;

namespace FinalApp
{
    public partial class MainWindow : Window
    {
        string _serverIP;
        List<string> _codes = new List<string>();
        bool noServer = true;
        string previousIPText="";
        int defTcp = 5000;
        int defUdp = 5001;

        private TcpListener? _listener;
        private UdpClient? _udpListener;
        private Thread? _serverThread;
        private Thread? _udpThread;

        int _port;
        public MainWindow()
        {
            if (!File.Exists("udpPort.txt"))
            {
                _port = defUdp;
                SavePort("udpPort.txt");
            }
            if (!File.Exists("tcpPort.txt"))
            {
                _port = defTcp;
                SavePort("tcpPort.txt");
            }

            InitializeComponent();

            _serverThread = new Thread(StartTcpServer);
            _serverThread.IsBackground = true;
            _serverThread.Start(); //I start a server

            _udpThread = new Thread(StartUdpListener);
            _udpThread.IsBackground = true;
            _udpThread.Start(); // I start listening for connections
            
            FindServer(); // I try to find a server

        }

        private void SavePort(string filePath)
        {
            File.WriteAllText(filePath, _port.ToString());
        }
        private int GetPort(string filePath)
        {
            if (File.Exists(filePath))
            {
                string portTxt = File.ReadAllText(filePath);
                if (int.TryParse(filePath,out _port))
                {
                    return _port;
                }
                else
                {
                    if (filePath == "tcpPort.txt")
                    {
                        return defTcp;
                    }
                    else if (filePath == "udpPort")
                    {
                        return defUdp;
                    }
                    else
                    {
                        return 0;
                    }
                }
            }
            else
            {
                if (filePath == "tcpPort.txt")
                {
                    return defTcp;
                }
                else if (filePath == "udpPort")
                {
                    return defUdp;
                }
                else
                {
                    return 0;
                }
            }
        }
        private void ChangePort_Click(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(txtPortChange.Text,out _port))
            {
                SavePort("tcpPort.txt");
            }
        }
        private void Connect_Click(object sender, RoutedEventArgs e)
        {
            SendMessage("CONNECT");
        }
        private void Disconnect_Click(object sender, RoutedEventArgs e)
        {
            SendMessage("DISCONNECT");
        }
        private void Start_Click(object sender, RoutedEventArgs e)
        {
            SendMessage("START_READING");
        }
        private void Stop_Click(object sender, RoutedEventArgs e)
        {
            SendMessage("STOP_READING");
        }
        private void SendMessage(string messageSend)
        {
            if (txtIP.Text != "" && (noServer || txtIP.Text != previousIPText))
            {
                noServer=false;
                _serverIP = txtIP.Text;
                previousIPText = txtIP.Text;
                LogMessage(_serverIP);
            }
            if (_serverIP == null || noServer)
            {
                FindServer();
            }
            try
            {
                using (var client = new TcpClient(_serverIP, 5000))
                {
                    string message = messageSend;
                    byte[] messageBytes = Encoding.UTF8.GetBytes(message);

                    var stream = client.GetStream();
                    stream.Write(messageBytes, 0, messageBytes.Length);
                    LogMessage("Sent: " + message);

                }
            }
            catch (Exception ex)
            {
                noServer = true;
                LogMessage($"Error{ex.Message}");
            }
        }
        private void FindServer()
        {
            try
            {
                using (UdpClient udpClient = new UdpClient())
                {
                    udpClient.EnableBroadcast = true;
                    IPEndPoint endPoint = new IPEndPoint(IPAddress.Broadcast, GetPort("udpPort.txt"));

                    string discoveryMessage = "DISCOVER_SERVER";
                    byte[] discoveryBytes = Encoding.UTF8.GetBytes(discoveryMessage);
                    udpClient.Send(discoveryBytes, discoveryBytes.Length, endPoint);
                    LogMessage("Broadcasting...");

                    udpClient.Client.ReceiveTimeout = 3000; // Increase timeout to allow multiple responses
                    IPEndPoint serverEndPoint = new IPEndPoint(IPAddress.Any, 0);
                    string localIP = GetLocalIPAddress(); // Method to get your machine's IP

                    List<string> discoveredServers = new List<string>();

                    while (true)
                    {
                        try
                        {
                            // Receive response from servers
                            byte[] response = udpClient.Receive(ref serverEndPoint);
                            string responseMessage = Encoding.UTF8.GetString(response);

                            LogMessage($"Response from: {serverEndPoint.Address}");

                            // Ignore responses from your own machine
                            if (serverEndPoint.Address.ToString() == localIP)
                            {
                                LogMessage("Ignoring response from local machine.");
                                continue;
                            }

                            // Check for the expected response
                            if (responseMessage == "SERVER_FOUND" &&
                                !discoveredServers.Contains(serverEndPoint.Address.ToString()))
                            {
                                discoveredServers.Add(serverEndPoint.Address.ToString());
                                LogMessage($"Server discovered: {serverEndPoint.Address}");
                            }
                        }
                        catch (SocketException ex)
                        {
                            // Timeout reached, break the loop
                            if (ex.SocketErrorCode == SocketError.TimedOut)
                            {
                                LogMessage("Discovery timeout reached.");
                                break;
                            }
                            else
                            {
                                throw;
                            }
                        }
                    }

                    // Choose a server other than the local machine, if any
                    if (discoveredServers.Count > 0)
                    {
                        _serverIP = discoveredServers.First(); // Select the first discovered server
                        noServer = false;
                        LogMessage($"Selected server: {_serverIP}");
                    }
                    else
                    {
                        noServer = true;
                        LogMessage("No servers discovered.");
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Error: {ex.Message}");
            }
        }
        private string GetLocalIPAddress()
        {
            //finding the local ip adress using the host name so that it doesnt connect to it 
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    return ip.ToString();
                }
            }
            throw new Exception("No IPv4 address found for the local machine.");
        }
        private void LogMessage(string log)
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    txtLog.AppendText(log + Environment.NewLine);
                    txtLog.ScrollToEnd();
                }
                );
            }
            catch (Exception e) { }
        }
        private void LogData(string log)
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    dataLog.AppendText(log + Environment.NewLine);
                    dataLog.ScrollToEnd();
                }
                );
            }
            catch (Exception e) { }
        }
        private void StartUdpListener()
        {
            int udpPort = GetPort("udpPort.txt");
            _udpListener = new UdpClient(udpPort);
            var endPoint = new IPEndPoint(IPAddress.Any, udpPort);

            while (true)
            {
                try
                {
                    byte[] request = _udpListener.Receive(ref endPoint);
                    string message = Encoding.UTF8.GetString(request);

                    if (message == "DISCOVER_SERVER")
                    {
                        string responseMessage = "SERVER_FOUND";
                        byte[] response = Encoding.UTF8.GetBytes(responseMessage);
                        _udpListener.Send(response, response.Length, endPoint);
                        LogMessage($"Discovery request received from {endPoint.Address}");
                    }
                }
                catch (Exception ex)
                {
                    LogMessage($"Error: {ex.Message}");
                }
            }
        }
        private void StartTcpServer()
        {
            int tcpPort = GetPort("tcpPort");
            _listener = new TcpListener(IPAddress.Any, tcpPort);
            _listener.Start();
            while (true)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    var stream = client.GetStream();
                    byte[] buffer = new byte[1024];
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    string receivedMessage = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    LogMessage($"Received: {receivedMessage}");

                    bool validCode = true;
                    for (int i = 0; i < _codes.Count; i++)
                    {
                        if (receivedMessage == _codes[i])
                        {
                            validCode = false;
                            break;
                        }
                        else
                        {
                            validCode = true;
                        }
                    }
                    if (validCode == true)
                    {
                        _codes.Add(receivedMessage);
                    }
                    client.Close();
                    WriteCodes_Click(null, null);
                }
                catch (Exception ex)
                {
                    LogMessage($"Received: {ex.Message}");
                }
            }
        }
        private void WriteCodes_Click(object sender, RoutedEventArgs e)
        {
            for (int i = 0; i < _codes.Count; i++)
            {
                LogData(_codes[i]);
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _listener?.Stop();
            _udpListener?.Close();
            //_serverThread?.Abort();
            //_udpThread?.Abort();
            Environment.Exit(0);
            base.OnClosed(e);
        }
    }
}