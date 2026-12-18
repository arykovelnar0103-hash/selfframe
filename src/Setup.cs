// SelfFrame setup and uninstaller in one file.
// Switches: /uninstall, /all (with /uninstall: remove the receiver too), /quiet (no window, exit code 0 or 1).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Shapes;
using Microsoft.Win32;

[assembly: AssemblyTitle("SelfFrame Setup")]
[assembly: AssemblyProduct("SelfFrame")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace SelfFrame.Setup
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Func<string, bool> has = name => args.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            bool remove = has("/uninstall"), quiet = has("/quiet");
            var engine = new Engine();
            string me = Assembly.GetExecutingAssembly().Location;

            if (remove && System.IO.Path.GetDirectoryName(me).Equals(engine.Folder, StringComparison.OrdinalIgnoreCase))
            {
                // A program cannot delete its own folder, so a copy does it
                string copy = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "SelfFrame-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
                File.Copy(me, copy);
                Process.Start(new ProcessStartInfo(copy, string.Join(" ", args)) { UseShellExecute = false });
                return 0;
            }
            int code = 0;
            if (quiet)
            {
                try { if (remove) engine.Uninstall(has("/all")); else engine.Install(); }
                catch (Exception e) { engine.Log("FAILED: " + e); code = 1; }
            }
            else new Application().Run(new Wizard(engine, remove).Window);
            if (remove) Engine.DeleteLater(me);
            return code;
        }
    }

    sealed class SetupException : Exception { public SetupException(string key) : base(key) { } }

    sealed class Engine
    {
        // The release SelfFrame is tested with. Update the address and the checksum together.
        const string ReceiverUrl = "https://github.com/leapbtw/uxplay-windows/releases/download/2.0.0.1736/uxplaywindows-installer.msi";
        const string ReceiverHash = "d499873a18403e7594ca5e780cc0833cfa58d6e3a794fa1d360f41be3eb78077";
        const string ReceiverFile = "uxplaywindows-installer.msi";
        const string RuleName = "SelfFrame receiver";
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        const string Version = "1.0.0";

        readonly string files = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        readonly string logFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "SelfFrame-Setup.log");
        public Action<string, double> Report = delegate { };

        public string Folder { get { return System.IO.Path.Combine(files, "SelfFrame"); } }
        string App { get { return System.IO.Path.Combine(Folder, "SelfFrame.exe"); } }
        string Uninstaller { get { return System.IO.Path.Combine(Folder, "Uninstall.exe"); } }
        string ReceiverFolder { get { return System.IO.Path.Combine(files, "uxplay-windows"); } }
        string ReceiverExe { get { return System.IO.Path.Combine(ReceiverFolder, "uxplay-windows.exe"); } }
        static string Desktop { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "SelfFrame.lnk"); } }
        static string Menu { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "SelfFrame.lnk"); } }

        public void Log(string text)
        {
            try { File.AppendAllText(logFile, DateTime.Now.ToString("HH:mm:ss ") + text + Environment.NewLine); }
            catch (IOException) { }
        }

        void Step(string key, double part) { Log(key); Report(key, part); }

        // --- Install --------------------------------------------------------
        public void Install()
        {
            Log("--- install " + Version);
            if (!Environment.Is64BitOperatingSystem || Environment.OSVersion.Version.Major < 10) throw new SetupException("eWindows");
            Step("pClose", 0.02);
            CloseApps();
            bool ours = ReceiverIsOurs();
            if (!File.Exists(ReceiverExe)) { InstallReceiver(); ours = true; }
            Step("pFix", 0.88);
            UseSystemCompiler();
            AllowLocalNetwork();
            Step("pCopy", 0.94);
            Directory.CreateDirectory(Folder);
            using (Stream from = Assembly.GetExecutingAssembly().GetManifestResourceStream("SelfFrame.exe"))
            using (FileStream to = File.Create(App)) from.CopyTo(to);
            string me = Assembly.GetExecutingAssembly().Location;
            if (!me.Equals(Uninstaller, StringComparison.OrdinalIgnoreCase)) File.Copy(me, Uninstaller, true);
            Shortcut(Desktop); Shortcut(Menu);
            Register(ours);
            StartFinder();
            Step("pDone", 1);
        }

        void InstallReceiver()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "SelfFrame-" + Guid.NewGuid().ToString("N"));
            string beside = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), ReceiverFile);
            FileStream verified = OpenVerified(beside);
            try
            {
                string msi = beside;
                if (verified == null)
                {
                    Directory.CreateDirectory(folder);
                    msi = System.IO.Path.Combine(folder, ReceiverFile);
                    Download(msi);
                    Step("pVerify", 0.7);
                    verified = OpenVerified(msi);
                    if (verified == null) throw new SetupException("eHash");
                }
                else Log("using the receiver installer found next to the setup");
                Step("pReceiver", 0.74);
                // The verified file stays open for reading, so it cannot be swapped before msiexec reads it
                int code = Run("msiexec.exe", "/i \"" + msi + "\" /qn /norestart");
                if (code != 0 && code != 3010 || !File.Exists(ReceiverExe)) throw new SetupException(code == 1618 ? "eBusy" : "eReceiver");
                CloseApps(); // in case its installer started the receiver
                // People should open SelfFrame, a second icon next to it only confuses
                File.Delete(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "uxplay-windows.lnk"));
            }
            finally
            {
                if (verified != null) verified.Dispose();
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (IOException) { }
            }
        }

        /// <summary>Returns an open read-only stream if the file exists and its checksum is right, otherwise null.</summary>
        FileStream OpenVerified(string path)
        {
            if (!File.Exists(path)) return null;
            var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            string hash;
            using (SHA256 sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
            if (hash == ReceiverHash) return s;
            Log("wrong checksum, file rejected: " + path);
            s.Dispose();
            return null;
        }

        void Download(string path)
        {
            Step("pDownload", 0.05);
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(ReceiverUrl);
                request.UserAgent = "SelfFrame-Setup";
                request.Timeout = request.ReadWriteTimeout = 30000;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (Stream from = response.GetResponseStream())
                using (FileStream to = File.Create(path))
                {
                    var buffer = new byte[131072];
                    long total = Math.Max(1, response.ContentLength), done = 0;
                    int n, shown = -1;
                    while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        to.Write(buffer, 0, n);
                        done += n;
                        int percent = (int)(100 * done / total);
                        if (percent != shown) { shown = percent; Report("pDownload", 0.05 + 0.65 * Math.Min(1, (double)done / total)); }
                    }
                }
            }
            catch (WebException e) { Log(e.Message); throw new SetupException("eDownload"); }
            catch (IOException e) { Log(e.Message); throw new SetupException("eDownload"); }
        }

        /// <summary>The bundled compiler library does not match every Windows build and freezes the picture. Windows has its own.</summary>
        void UseSystemCompiler()
        {
            string bundled = System.IO.Path.Combine(ReceiverFolder, "D3Dcompiler_47.dll"), off = bundled + ".bak";
            if (!File.Exists(bundled) || !File.Exists(System.IO.Path.Combine(Environment.SystemDirectory, "D3DCompiler_47.dll"))) return;
            if (File.Exists(off)) File.Delete(off);
            File.Move(bundled, off);
        }

        void AllowLocalNetwork()
        {
            foreach (string exe in new[] { ReceiverExe, System.IO.Path.Combine(ReceiverFolder, "mDNSResponder.exe") })
            {
                // Windows may have stored a block or a wide-open rule for the program earlier
                Run("netsh.exe", "advfirewall firewall delete rule name=all dir=in program=\"" + exe + "\"");
                if (Run("netsh.exe", "advfirewall firewall add rule name=\"" + RuleName + "\" dir=in action=allow program=\"" + exe + "\" remoteip=localsubnet profile=any enable=yes") != 0)
                    throw new SetupException("eFirewall");
            }
        }

        /// <summary>The iPhone finds the laptop through this service. The receiver's installer leaves it stopped until a reboot.</summary>
        void StartFinder()
        {
            const string name = "Bonjour Service";
            if (!ServiceController.GetServices().Any(s => s.ServiceName == name))
                Run(System.IO.Path.Combine(ReceiverFolder, "mDNSResponder.exe"), "-install");
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    using (var s = new ServiceController(name))
                    {
                        if (s.Status == ServiceControllerStatus.Stopped) s.Start();
                        s.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
                        Log(name + " is running");
                        return;
                    }
                }
                catch (InvalidOperationException e) { Log(name + ": " + (e.InnerException ?? e).Message); Thread.Sleep(1000); }
                catch (System.ServiceProcess.TimeoutException e) { Log(name + ": " + e.Message); }
            }
            throw new SetupException("eFinder");
        }

        void Register(bool receiverIsOurs)
        {
            using (RegistryKey root = Machine())
            using (RegistryKey k = root.CreateSubKey(UninstallKey + @"\SelfFrame"))
            {
                k.SetValue("DisplayName", "SelfFrame");
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", "SelfFrame");
                k.SetValue("DisplayIcon", App);
                k.SetValue("InstallLocation", Folder);
                k.SetValue("UninstallString", "\"" + Uninstaller + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + Uninstaller + "\" /uninstall /quiet");
                k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
                k.SetValue("EstimatedSize", (int)((new FileInfo(App).Length + new FileInfo(Uninstaller).Length) / 1024));
                k.SetValue("ReceiverInstalled", receiverIsOurs ? 1 : 0);
            }
        }

        // --- Uninstall ------------------------------------------------------
        public bool ReceiverIsOurs()
        {
            using (RegistryKey root = Machine())
            using (RegistryKey k = root.OpenSubKey(UninstallKey + @"\SelfFrame"))
                return k != null && Convert.ToInt32(k.GetValue("ReceiverInstalled", 0)) == 1;
        }

        public bool ReceiverPresent { get { return File.Exists(ReceiverExe); } }

        public void Uninstall(bool withReceiver)
        {
            Log("--- uninstall" + (withReceiver ? " with receiver" : ""));
            Step("uClose", 0.1);
            CloseApps();
            foreach (string exe in new[] { ReceiverExe, System.IO.Path.Combine(ReceiverFolder, "mDNSResponder.exe") })
                Run("netsh.exe", "advfirewall firewall delete rule name=\"" + RuleName + "\" program=\"" + exe + "\"");
            string bundled = System.IO.Path.Combine(ReceiverFolder, "D3Dcompiler_47.dll");
            if (File.Exists(bundled + ".bak") && !File.Exists(bundled)) File.Move(bundled + ".bak", bundled);
            if (withReceiver)
            {
                Step("uReceiver", 0.3);
                string product = ReceiverProduct();
                if (product != null)
                {
                    int code = Run("msiexec.exe", "/x " + product + " /qn /norestart");
                    if (code != 0 && code != 3010 && code != 1605) throw new SetupException(code == 1618 ? "eBusy" : "eRemove");
                }
            }
            Step("uFiles", 0.8);
            File.Delete(Desktop); File.Delete(Menu);
            DeleteFolder(Folder);
            DeleteFolder(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SelfFrame"));
            using (RegistryKey root = Machine()) root.DeleteSubKeyTree(UninstallKey + @"\SelfFrame", false);
            Step("uDone", 1);
        }

        static string ReceiverProduct()
        {
            using (RegistryKey root = Machine())
            using (RegistryKey all = root.OpenSubKey(UninstallKey))
                foreach (string name in all.GetSubKeyNames())
                    using (RegistryKey k = all.OpenSubKey(name))
                        if (k != null && (k.GetValue("DisplayName") as string) == "uxplay-windows" && name.StartsWith("{")) return name;
            return null;
        }

        // Only the program files are removed; the uninstaller itself may still be closing
        static void DeleteFolder(string path)
        {
            for (int i = 0; ; i++)
            {
                try { if (Directory.Exists(path)) Directory.Delete(path, true); return; }
                catch (IOException) { if (i > 25) throw; }
                catch (UnauthorizedAccessException) { if (i > 25) throw; }
                Thread.Sleep(200);
            }
        }

        // --- Helpers --------------------------------------------------------
        static RegistryKey Machine() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        static void CloseApps()
        {
            // SelfFrame gets a chance to close properly and to give the receiver its settings back
            foreach (Process p in Process.GetProcessesByName("SelfFrame"))
                using (p) { try { if (!p.CloseMainWindow() || !p.WaitForExit(8000)) p.Kill(); p.WaitForExit(3000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } }
            foreach (string name in new[] { "uxplay-windows", "uxplay-bluetooth-beacon" })
                foreach (Process p in Process.GetProcessesByName(name))
                    using (p) { try { p.Kill(); p.WaitForExit(4000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } }
        }

        int Run(string file, string arguments)
        {
            string exe = System.IO.Path.Combine(Environment.SystemDirectory, file);
            using (Process p = Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true }))
            {
                p.WaitForExit();
                Log(file + " " + arguments + " -> " + p.ExitCode);
                return p.ExitCode;
            }
        }

        void Shortcut(string path)
        {
            Type type = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(type);
            object link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
            Action<string, object> set = (name, value) => link.GetType().InvokeMember(name, BindingFlags.SetProperty, null, link, new[] { value });
            set("TargetPath", App); set("WorkingDirectory", Folder);
            link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }

        /// <summary>Explorer starts the app without the administrator rights of the setup.</summary>
        public void Launch() { Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + App + "\"") { UseShellExecute = false }); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool MoveFileEx(string from, string to, int flags);
        public static void DeleteLater(string path) { MoveFileEx(path, null, 4); }
    }

    sealed class Wizard
    {
        static readonly Dictionary<string, string[]> Map = new Dictionary<string, string[]>
        {
            { "title", new[] { "Установить SelfFrame", "Install SelfFrame" } },
            { "lead", new[] { "Видеть себя на ноутбуке, пока снимаешь на айфон.", "See yourself on the laptop while filming with an iPhone." } },
            { "detailNew", new[] { "Будет установлено:\n•  SelfFrame\n•  uxplay-windows от leapbtw, принимает экран айфона (92 МБ, с GitHub)\n•  доступ к нему только из твоей сети Wi-Fi", "This will install:\n•  SelfFrame\n•  uxplay-windows by leapbtw, receives the iPhone screen (92 MB, from GitHub)\n•  access to it from your own Wi-Fi network only" } },
            { "detailHave", new[] { "Будет установлено:\n•  SelfFrame\n•  доступ к приёмнику только из твоей сети Wi-Fi\nПриёмник uxplay-windows уже есть, скачивать его не нужно.", "This will install:\n•  SelfFrame\n•  access to the receiver from your own Wi-Fi network only\nThe uxplay-windows receiver is already here, no download needed." } },
            { "go", new[] { "Установить", "Install" } },
            { "working", new[] { "Устанавливаю", "Installing" } },
            { "done", new[] { "Готово", "Done" } },
            { "doneLead", new[] { "Ярлык SelfFrame на рабочем столе. Айфон и ноутбук должны быть в одной сети Wi-Fi.", "SelfFrame is on your desktop. Keep the iPhone and the laptop on the same Wi-Fi." } },
            { "open", new[] { "Открыть SelfFrame", "Open SelfFrame" } },
            { "uTitle", new[] { "Удалить SelfFrame", "Uninstall SelfFrame" } },
            { "uLead", new[] { "Удалятся программа, её настройки, ярлыки и правило брандмауэра.", "This removes the app, its settings, the shortcuts and the firewall rule." } },
            { "uReceiverToo", new[] { "Удалить и приёмник uxplay-windows", "Remove the uxplay-windows receiver too" } },
            { "uGo", new[] { "Удалить", "Uninstall" } },
            { "uWorking", new[] { "Удаляю", "Uninstalling" } },
            { "uDoneTitle", new[] { "SelfFrame удалён", "SelfFrame is removed" } },
            { "close", new[] { "Закрыть", "Close" } },
            { "again", new[] { "Попробовать снова", "Try again" } },
            { "problem", new[] { "Не получилось", "That did not work" } },

            { "pClose", new[] { "Закрываю запущенные программы", "Closing running programs" } },
            { "pDownload", new[] { "Скачиваю приёмник", "Downloading the receiver" } },
            { "pVerify", new[] { "Проверяю скачанный файл", "Checking the downloaded file" } },
            { "pReceiver", new[] { "Ставлю приёмник", "Installing the receiver" } },
            { "pFix", new[] { "Настраиваю приёмник и доступ в сети", "Setting up the receiver and network access" } },
            { "pCopy", new[] { "Копирую SelfFrame", "Copying SelfFrame" } },
            { "pDone", new[] { "Готово", "Done" } },
            { "uClose", new[] { "Закрываю программу", "Closing the app" } },
            { "uReceiver", new[] { "Удаляю приёмник", "Removing the receiver" } },
            { "uFiles", new[] { "Удаляю файлы и ярлыки", "Removing files and shortcuts" } },
            { "uDone", new[] { "Готово", "Done" } },

            { "eWindows", new[] { "Нужна 64-битная Windows 10 или 11.", "64-bit Windows 10 or 11 is required." } },
            { "eDownload", new[] { "Приёмник не скачался. Проверь интернет и доступ к github.com.", "The receiver could not be downloaded. Check the internet connection and access to github.com." } },
            { "eHash", new[] { "Скачанный файл отличается от проверенного, поэтому он не запускался.", "The downloaded file differs from the tested one, so it was not run." } },
            { "eBusy", new[] { "Windows сейчас ставит другую программу. Дождись конца и попробуй снова.", "Windows is installing something else. Wait for it to finish and try again." } },
            { "eReceiver", new[] { "Приёмник не установился. Перезагрузи ноутбук и попробуй снова.", "The receiver was not installed. Restart the laptop and try again." } },
            { "eFirewall", new[] { "Не удалось открыть доступ в брандмауэре Windows. Возможно, им управляет другой антивирус.", "Windows Firewall did not accept the rule. Another security program may be managing it." } },
            { "eFinder", new[] { "Всё установлено, только служба поиска айфона не запустилась. Перезагрузи ноутбук и открой SelfFrame.", "Everything is installed, but the service that lets the iPhone find this laptop did not start. Restart the laptop and open SelfFrame." } },
            { "eRemove", new[] { "Приёмник не удалился. Его можно убрать в «Параметры → Приложения».", "The receiver was not removed. You can remove it in Settings > Apps." } },
            { "eOther", new[] { "Неожиданная ошибка. Подробности в файле SelfFrame-Setup.log в папке %TEMP%.", "Unexpected error. Details are in SelfFrame-Setup.log in the %TEMP% folder." } }
        };

        enum Page { Ask, Working, Done, Problem }
        public readonly Window Window;
        readonly Engine engine;
        readonly bool remove;
        bool russian;
        Page page = Page.Ask;
        string step = "", error = "";

        public Wizard(Engine setupEngine, bool uninstall)
        {
            engine = setupEngine; remove = uninstall;
            string culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            russian = culture == "ru" || culture == "kk";
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.xaml")) Window = (Window)XamlReader.Load(s);
            Find<Border>("Root").MouseLeftButtonDown += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed) Window.DragMove(); };
            Find<Button>("Cancel").Click += delegate { Window.Close(); };
            Find<Button>("Language").Click += delegate { russian = !russian; Refresh(); };
            Find<Button>("Go").Click += delegate { Go(); };
            Window.Closing += (s, e) => { if (page == Page.Working) e.Cancel = true; };
            Window.KeyDown += (s, e) => { if (e.Key == Key.Escape) Window.Close(); };
            if (remove && engine.ReceiverPresent)
            {
                Find<CheckBox>("WithReceiver").Visibility = Visibility.Visible;
                Find<CheckBox>("WithReceiver").IsChecked = engine.ReceiverIsOurs();
            }
            engine.Report = (key, part) => Window.Dispatcher.BeginInvoke(new Action(() =>
            {
                step = key; Find<Rectangle>("ProgressFill").Width = Find<Grid>("Progress").ActualWidth * part; Refresh();
            }));
            Refresh();
        }

        T Find<T>(string name) where T : class { return Window.FindName(name) as T; }
        string Text(string key) { return Map[key][russian ? 0 : 1]; }

        async void Go()
        {
            if (page == Page.Done) { if (!remove) engine.Launch(); Window.Close(); return; }
            bool receiverToo = Find<CheckBox>("WithReceiver").IsChecked == true && Find<CheckBox>("WithReceiver").Visibility == Visibility.Visible;
            page = Page.Working; step = remove ? "uClose" : "pClose"; Refresh();
            try
            {
                await Task.Run(() => { if (remove) engine.Uninstall(receiverToo); else engine.Install(); });
                page = Page.Done;
            }
            catch (SetupException e) { engine.Log("FAILED: " + e.Message); error = e.Message; page = Page.Problem; }
            catch (Exception e) { engine.Log("FAILED: " + e); error = "eOther"; page = Page.Problem; }
            Refresh();
        }

        void Refresh()
        {
            bool ask = page == Page.Ask, working = page == Page.Working, problem = page == Page.Problem;
            Find<TextBlock>("Headline").Text = Text(problem ? "problem" : working ? (remove ? "uWorking" : "working") : ask ? (remove ? "uTitle" : "title") : remove ? "uDoneTitle" : "done");
            Find<TextBlock>("Lead").Text = problem ? Text(error) : working ? Text(step) : ask ? Text(remove ? "uLead" : "lead") : remove ? "" : Text("doneLead");
            Find<TextBlock>("Detail").Text = ask && !remove ? Text(engine.ReceiverPresent ? "detailHave" : "detailNew") : "";
            Find<TextBlock>("WithReceiverText").Text = Text("uReceiverToo");
            Find<TextBlock>("Detail").Visibility = ask && !remove ? Visibility.Visible : Visibility.Collapsed;
            if (!ask) Find<CheckBox>("WithReceiver").Opacity = 0;
            Find<CheckBox>("WithReceiver").IsEnabled = ask;
            Find<Grid>("Progress").Visibility = working ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("Go").Visibility = working ? Visibility.Collapsed : Visibility.Visible;
            Find<Button>("Go").Content = Text(problem ? "again" : ask ? (remove ? "uGo" : "go") : remove ? "close" : "open");
            Find<Button>("Cancel").IsEnabled = !working;
            Find<Button>("Language").Content = russian ? "EN" : "RU";
        }
    }
}
