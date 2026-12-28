using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Program {
    public static bool Valid(string host) {
        return Regex.IsMatch(host, @"\A(?:[a-zA-Z0-9_][a-zA-Z0-9_.-]*@)?[a-zA-Z0-9][a-zA-Z0-9_.-]{0,127}\z") && host.Length <= 128;
    }

    public static string Arguments(string directory, int port) {
        return "--user-data-dir=\"" + directory + "\" --no-first-run --proxy-server=socks5://127.0.0.1:" + port + " https://claude.ai/";
    }

    [STAThread]
    static int Main(string[] args) {
        if (args.Length == 1 && args[0] == "--test") {
            return Valid("user@host.example") && Valid("work") && !Valid("-oProxyCommand=x")
                && !Valid("a b") && !Valid("../x") && !Valid("x\n")
                && Arguments("a b", 1080).Contains("\"a b\" --no-first-run --proxy-server=socks5://127.0.0.1:1080 ") ? 0 : 1;
        }
        Application.EnableVisualStyles();
        Application.Run(new Launcher());
        return 0;
    }
}

class Launcher : Form {
    readonly ComboBox host = new ComboBox();
    readonly Button toggle = new Button();
    readonly Label status = new Label();
    readonly Timer timer = new Timer { Interval = 500 };
    readonly string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiniBrowserWin");
    Process ssh;
    string edge, directory;
    int port;
    bool opened;

    public Launcher() {
        Text = "MiniBrowser  /  Windows";
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(480, 210);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        Controls.Add(new Label { Text = "Профиль SSH  ·  имя из config или user@host", Left=20, Top=18, Width=440 });
        host.SetBounds(20, 46, 440, 30);
        if (Directory.Exists(root))
            foreach (string path in Directory.GetDirectories(root, "profile-*"))
                host.Items.Add(Path.GetFileName(path).Substring(8));
        if (host.Items.Count > 0) host.SelectedIndex = 0;
        toggle.SetBounds(20, 88, 440, 38);
        toggle.Text = "Подключиться и открыть Edge";
        toggle.Click += delegate {
            try {
                if (ssh == null) StartTunnel();
                else StopTunnel("Туннель закрыт. Закройте окно профиля Edge.");
            } catch (Exception ex) { StopTunnel(ex.Message); }
        };
        status.SetBounds(20, 138, 440, 66);
        status.Text = "Перед запуском закройте предыдущие окна этого профиля Edge.";
        Controls.AddRange(new Control[] { host, toggle, status });
        AcceptButton = toggle;
        timer.Tick += CheckTunnel;
        FormClosing += delegate { StopTunnel(""); };
    }

    void StartTunnel() {
        string name = host.Text.Trim();
        if (!Program.Valid(name)) throw new ArgumentException("Введите SSH-псевдоним или user@host.");
        edge = null;
        foreach (var location in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData }) {
            string path = Path.Combine(Environment.GetFolderPath(location), @"Microsoft\Edge\Application\msedge.exe");
            if (File.Exists(path)) { edge = path; break; }
        }
        if (edge == null) throw new FileNotFoundException("Установите Microsoft Edge.");
        directory = Path.Combine(root, "profile-" + name);
        Directory.CreateDirectory(directory);
        if (!host.Items.Contains(name)) host.Items.Add(name);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        string client = Path.Combine(Environment.SystemDirectory, @"OpenSSH\ssh.exe");
        if (!File.Exists(client)) throw new FileNotFoundException("Установите компонент Windows «Клиент OpenSSH».");
        ssh = Process.Start(new ProcessStartInfo(client, "-N -o ExitOnForwardFailure=yes -o ServerAliveInterval=20 -D 127.0.0.1:" + port + " " + name) { UseShellExecute=true });
        host.Enabled = false;
        toggle.Text = "Отключить SSH";
        status.Text = "Ожидаю SSH. Проверьте запросы в окне OpenSSH.";
        opened = false;
        timer.Start();
    }

    void CheckTunnel(object sender, EventArgs e) {
        try {
            if (ssh.HasExited) { StopTunnel("SSH завершён. Проверьте подключение командой ssh в терминале."); return; }
            if (opened) return;
            using (var socket = new TcpClient()) {
                try { socket.Connect(IPAddress.Loopback, port); }
                catch (SocketException) { return; }
                socket.ReceiveTimeout = 1000;
                var stream = socket.GetStream();
                stream.Write(new byte[] {5,1,0}, 0, 3);
                if (stream.ReadByte()!=5 || stream.ReadByte()!=0 || ssh.HasExited)
                    throw new IOException("SOCKS5 недоступен.");
            }
            Process.Start(edge, Program.Arguments(directory, port));
            opened = true;
            status.Text = "SOCKS5 отвечает на 127.0.0.1:" + port + ". Проверьте внешний IP в открывшемся окне Edge.";
        } catch (Exception ex) { StopTunnel(ex.Message); }
    }

    void StopTunnel(string message) {
        timer.Stop();
        if (ssh != null) {
            try { if (!ssh.HasExited) ssh.Kill(); }
            catch (InvalidOperationException) {}
            catch (System.ComponentModel.Win32Exception ex) { message = ex.Message + " Закройте SSH вручную."; }
            ssh.Dispose();
            ssh = null;
        }
        host.Enabled = true;
        toggle.Text = "Подключиться и открыть Edge";
        status.Text = message;
    }
}
