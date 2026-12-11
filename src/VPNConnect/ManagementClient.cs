using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace VPNConnect
{
    /// <summary>
    /// Line-based client for OpenVPN's management interface on 127.0.0.1. Start it from the UI thread: every
    /// callback then runs on the UI thread too. The interface is password protected, so another local program
    /// cannot take over the session.
    /// </summary>
    sealed class ManagementClient
    {
        public event Action Ready;
        public event Action<string> Line;
        public event Action Closed;

        TcpClient tcp;
        NetworkStream stream;
        bool closed;

        public async void Connect(int port, string password, DateTime deadline)
        {
            while (true)
            {
                if (closed) return;
                var candidate = new TcpClient();
                try
                {
                    await candidate.ConnectAsync(IPAddress.Loopback, port);
                    tcp = candidate;
                    break;
                }
                catch (Exception)
                {
                    candidate.Close();
                    if (DateTime.UtcNow > deadline)
                    {
                        if (!closed) Closed?.Invoke();
                        return;
                    }
                    await Task.Delay(250);
                }
            }
            if (closed)
            {
                tcp.Close();
                return;
            }
            stream = tcp.GetStream();
            var decoder = Encoding.UTF8.GetDecoder();
            var bytes = new byte[8192];
            var chars = new char[8192];
            var pending = new StringBuilder();
            bool authed = false;
            try
            {
                while (!closed)
                {
                    int n = await stream.ReadAsync(bytes, 0, bytes.Length);
                    if (n == 0) break;
                    pending.Append(chars, 0, decoder.GetChars(bytes, 0, n, chars, 0));
                    if (!authed)
                    {
                        // The password prompt is not terminated by a newline.
                        var text = pending.ToString();
                        var prompt = text.IndexOf("ENTER PASSWORD:", StringComparison.Ordinal);
                        if (prompt >= 0)
                        {
                            pending.Remove(0, prompt + "ENTER PASSWORD:".Length);
                            Send(password);
                        }
                    }
                    while (true)
                    {
                        var text = pending.ToString();
                        var nl = text.IndexOf('\n');
                        if (nl < 0) break;
                        var line = text.Substring(0, nl).TrimEnd('\r');
                        pending.Remove(0, nl + 1);
                        if (!authed)
                        {
                            if (line.StartsWith("SUCCESS: password is correct", StringComparison.Ordinal))
                            {
                                authed = true;
                                Ready?.Invoke();
                            }
                            continue;
                        }
                        Line?.Invoke(line);
                    }
                }
            }
            catch (Exception) { }
            if (!closed)
            {
                closed = true;
                Closed?.Invoke();
            }
        }

        public void Send(string line)
        {
            var s = stream;
            if (s == null || closed) return;
            var data = Encoding.UTF8.GetBytes(line + "\n");
            try { s.Write(data, 0, data.Length); } catch (Exception) { }
        }

        public void Close()
        {
            closed = true;
            try { tcp?.Close(); } catch (Exception) { }
        }
    }
}
