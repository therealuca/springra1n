using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal static class RespringSession
{
    private const string PasswordPipeVariable = "RESPRING_USB_PASSWORD_PIPE";
    private const string Command = "if [ -x /var/jb/usr/bin/sbreload ]; then exec /var/jb/usr/bin/sbreload; " +
        "elif [ -x /usr/bin/sbreload ]; then exec /usr/bin/sbreload; " +
        "elif command -v sbreload >/dev/null 2>&1; then exec sbreload; " +
        "elif [ -x /var/jb/usr/bin/killall ]; then exec /var/jb/usr/bin/killall -TERM SpringBoard; " +
        "else exec killall -TERM SpringBoard; fi";

    internal static string OpenSshPath
    {
        get { return Path.Combine(Environment.SystemDirectory, "OpenSSH", "ssh.exe"); }
    }

    internal static Task<string> Run(UsbDevice device, int devicePort, string user, string password,
        CancellationToken cancellation)
    {
        return Execute(device, devicePort, user, password, Command, cancellation);
    }

    private static async Task<string> Execute(UsbDevice device, int devicePort, string user, string password,
        string command, CancellationToken cancellation)
    {
        if (!File.Exists(OpenSshPath))
            throw new IOException("Enable OpenSSH Client in Windows Optional Features, then try again.");

        using (var usb = await Task.Run(() => UsbMux.Connect(device.Serial, devicePort)).ConfigureAwait(false))
        {
            cancellation.ThrowIfCancellationRequested();
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.ExclusiveAddressUse = true;
            listener.Start(1);
            Task relay = Relay(listener, usb);
            string output;
            try
            {
                int localPort = ((IPEndPoint)listener.LocalEndpoint).Port;
                string pipeName = "respring-usb-" + Guid.NewGuid().ToString("N");
                var start = new ProcessStartInfo(OpenSshPath,
                    Arguments(device, devicePort, user, localPort, password.Length != 0, command));
                start.UseShellExecute = false;
                start.CreateNoWindow = true;
                start.RedirectStandardInput = true;
                start.RedirectStandardOutput = true;
                start.RedirectStandardError = true;
                start.EnvironmentVariables.Remove(PasswordPipeVariable);
                start.EnvironmentVariables.Remove("SSH_ASKPASS");
                start.EnvironmentVariables.Remove("SSH_ASKPASS_REQUIRE");
                if (password.Length != 0)
                {
                    start.EnvironmentVariables[PasswordPipeVariable] = pipeName;
                    start.EnvironmentVariables["SSH_ASKPASS"] = System.Windows.Forms.Application.ExecutablePath;
                    start.EnvironmentVariables["SSH_ASKPASS_REQUIRE"] = "force";
                }
                using (var passwordPipe = password.Length == 0 ? null : CreatePasswordPipe(pipeName))
                using (var process = new Process { StartInfo = start, EnableRaisingEvents = true })
                {
                    var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                    process.Exited += (sender, args) => exit.TrySetResult(process.ExitCode);
                    Task passwordReply = passwordPipe == null ? Task.FromResult(0) : SendPassword(passwordPipe, password);
                    process.Start();
                    process.StandardInput.Close();
                    Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                    Task<string> stderr = process.StandardError.ReadToEndAsync();
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                    using (timeout.Token.Register(() => Stop(process)))
                    {
                        timeout.CancelAfter(TimeSpan.FromSeconds(30));
                        int result = await exit.Task.ConfigureAwait(false);
                        if (passwordPipe != null)
                            passwordPipe.Close();
                        await passwordReply.ConfigureAwait(false);
                        cancellation.ThrowIfCancellationRequested();
                        if (timeout.IsCancellationRequested)
                            throw new IOException("The SSH session timed out. Check your device before trying again.");
                        output = await stdout.ConfigureAwait(false);
                        string error = (await stderr.ConfigureAwait(false)).Trim();
                        if (result != 0)
                            throw new IOException(DescribeFailure(result, error));
                    }
                }
            }
            finally
            {
                listener.Stop();
                usb.Close();
            }
            await relay.ConfigureAwait(false);
            return output;
        }
    }

    private static string Arguments(UsbDevice device, int devicePort, string user, int localPort, bool usePassword,
        string command)
    {
        string alias;
        using (var sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(device.Serial));
            alias = "respring-usb-" + String.Concat(hash.Take(16).Select(value => value.ToString("x2"))) + "-" + devicePort;
        }
        string auth = usePassword ? "-o PreferredAuthentications=password -o NumberOfPasswordPrompts=1 " :
            "-o BatchMode=yes -o PreferredAuthentications=publickey ";
        return "-F none -T -o HostKeyAlias=" + alias + " -o StrictHostKeyChecking=accept-new " + auth +
            "-o CheckHostIP=no -o ClearAllForwardings=yes -o ConnectTimeout=10 " +
            "-o ServerAliveInterval=10 -o ServerAliveCountMax=2 -p " + localPort + " -l " + user +
            " 127.0.0.1 \"" + command + "\"";
    }

    private static NamedPipeServerStream CreatePasswordPipe(string name)
    {
        var security = new PipeSecurity();
        using (var identity = WindowsIdentity.GetCurrent())
        {
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(identity.User, PipeAccessRights.FullControl, AccessControlType.Allow));
        }
        return new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous, 0, 4096, security);
    }

    private static async Task SendPassword(NamedPipeServerStream pipe, string password)
    {
        try
        {
            await pipe.WaitForConnectionAsync().ConfigureAwait(false);
            using (var writer = new StreamWriter(pipe, new UTF8Encoding(false)))
                await writer.WriteLineAsync(password).ConfigureAwait(false);
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        catch (OperationCanceledException) { }
    }

    internal static int? ReplyToPasswordPrompt()
    {
        string pipeName = Environment.GetEnvironmentVariable(PasswordPipeVariable);
        if (String.IsNullOrEmpty(pipeName))
            return null;

        try
        {
            using (var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.In))
            using (var output = Console.OpenStandardOutput())
            {
                pipe.Connect(2500);
                pipe.CopyTo(output);
                output.Flush();
            }
            return 0;
        }
        catch (IOException) { return 1; }
        catch (TimeoutException) { return 1; }
    }

    private static string DescribeFailure(int result, string error)
    {
        if (error.IndexOf("HOST IDENTIFICATION HAS CHANGED", StringComparison.OrdinalIgnoreCase) >= 0 ||
            error.IndexOf("Host key verification failed", StringComparison.OrdinalIgnoreCase) >= 0)
            return "The device’s SSH identity changed. Verify it before updating the trusted key.";
        if (error.IndexOf("Permission denied", StringComparison.OrdinalIgnoreCase) >= 0 && result == 255)
            return "SSH sign-in was rejected. Check the username and password on your device.";
        if (result == 255)
            return "The SSH connection ended. Check that SSH is running on the selected port.";
        string lastLine = error.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        if (!String.IsNullOrWhiteSpace(lastLine) && lastLine.Length <= 140)
            return "The device reported: " + lastLine;
        return "The device returned exit code " + result + ". Check that the SSH user can restart SpringBoard.";
    }

    private static void Stop(Process process)
    {
        try { process.Kill(); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private static async Task Relay(TcpListener listener, TcpClient usb)
    {
        try
        {
            using (var local = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
            {
                local.NoDelay = true;
                Task upload = Copy(local, usb);
                Task download = Copy(usb, local);
                Task first = await Task.WhenAny(upload, download).ConfigureAwait(false);
                if (first.IsFaulted)
                {
                    local.Close();
                    usb.Close();
                }
                await Task.WhenAll(upload, download).ConfigureAwait(false);
            }
        }
        catch (IOException) { }
        catch (SocketException) { }
        catch (InvalidOperationException) { }
    }

    private static async Task Copy(TcpClient source, TcpClient destination)
    {
        await source.GetStream().CopyToAsync(destination.GetStream()).ConfigureAwait(false);
        destination.Client.Shutdown(SocketShutdown.Send);
    }
}
