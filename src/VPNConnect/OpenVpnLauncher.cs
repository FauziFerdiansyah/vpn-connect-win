using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;
using VPNConnect.Core;

namespace VPNConnect
{
    sealed class LaunchResult
    {
        public int Pid;
        public string Error;
        /// <summary>Kept open for the life of the OpenVPN process: the service reports a late exit error on it.</summary>
        public NamedPipeClientStream ServicePipe;
        public Process Direct;
    }

    /// <summary>
    /// Starts openvpn.exe. The normal path is OpenVPN's interactive service (installed with OpenVPN), which runs
    /// OpenVPN as this user and performs the privileged route and adapter work, so the app needs no admin rights.
    /// When the service is missing and the app itself is elevated, openvpn.exe is started directly.
    /// </summary>
    static class OpenVpnLauncher
    {
        const string ServicePipeName = @"openvpn\service";

        public static string Find(string overridePath)
        {
            if (!string.IsNullOrEmpty(overridePath) && File.Exists(overridePath)) return overridePath;
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (var key = hklm.OpenSubKey(@"SOFTWARE\OpenVPN"))
                    {
                        if (key == null) continue;
                        var exe = key.GetValue("exe_path") as string;
                        if (!string.IsNullOrEmpty(exe) && File.Exists(exe)) return exe;
                        var dir = key.GetValue("") as string;
                        if (!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, @"bin\openvpn.exe"))) return Path.Combine(dir, @"bin\openvpn.exe");
                    }
                }
                catch (Exception) { }
            }
            foreach (var root in new[] { Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            {
                if (string.IsNullOrEmpty(root)) continue;
                var candidate = Path.Combine(root, @"OpenVPN\bin\openvpn.exe");
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        public static bool IsElevated
        {
            get
            {
                using (var identity = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        /// <summary>Returns null when the interactive service is not reachable.</summary>
        public static async Task<LaunchResult> ViaService(string workdir, string configPath)
        {
            var pipe = new NamedPipeClientStream(".", ServicePipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Impersonation);
            try
            {
                await Task.Run(() => pipe.Connect(3000));
            }
            catch (Exception)
            {
                pipe.Dispose();
                return null;
            }
            try
            {
                try { pipe.ReadMode = PipeTransmissionMode.Message; } catch (Exception) { }
                // Startup data: working directory, options, and stdin, each NUL-terminated UTF-16.
                var data = Encoding.Unicode.GetBytes(workdir + "\0" + ConfigBuilder.ServiceOptions(configPath) + "\0" + "\0");
                await pipe.WriteAsync(data, 0, data.Length);
                var reply = await ReadMessage(pipe, TimeSpan.FromSeconds(20));
                int pid;
                string error;
                if (ConfigBuilder.ParseServiceReply(reply, out pid, out error))
                    return new LaunchResult { Pid = pid, ServicePipe = pipe };
                pipe.Dispose();
                return new LaunchResult { Error = error };
            }
            catch (Exception e)
            {
                pipe.Dispose();
                return new LaunchResult { Error = e.Message };
            }
        }

        public static async Task<string> ReadMessage(NamedPipeClientStream pipe, TimeSpan timeout)
        {
            var buffer = new byte[4096];
            var collected = new MemoryStream();
            var read = pipe.ReadAsync(buffer, 0, buffer.Length);
            // Task.Delay accepts at most about 24.8 days; anything longer means "no time limit".
            var limit = timeout.TotalMilliseconds >= int.MaxValue ? System.Threading.Timeout.InfiniteTimeSpan : timeout;
            if (await Task.WhenAny(read, Task.Delay(limit)) != read) throw new TimeoutException("OpenVPN service did not answer");
            var n = await read;
            if (n == 0) return "";
            collected.Write(buffer, 0, n);
            while (!MessageComplete(pipe))
            {
                n = await pipe.ReadAsync(buffer, 0, buffer.Length);
                if (n == 0) break;
                collected.Write(buffer, 0, n);
            }
            return Encoding.Unicode.GetString(collected.ToArray());
        }

        static bool MessageComplete(NamedPipeClientStream pipe)
        {
            try { return pipe.IsMessageComplete; } catch (InvalidOperationException) { return true; }
        }

        public static LaunchResult Direct(string exe, string workdir, string configPath, Action<string> onOutput)
        {
            var info = new ProcessStartInfo(exe, ConfigBuilder.ServiceOptions(configPath))
            {
                WorkingDirectory = workdir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            var p = new Process { StartInfo = info, EnableRaisingEvents = true };
            DataReceivedEventHandler handler = (s, e) => { if (e.Data != null) onOutput(e.Data); };
            p.OutputDataReceived += handler;
            p.ErrorDataReceived += handler;
            try
            {
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                return new LaunchResult { Pid = p.Id, Direct = p };
            }
            catch (Exception e)
            {
                return new LaunchResult { Error = e.Message };
            }
        }
    }
}
