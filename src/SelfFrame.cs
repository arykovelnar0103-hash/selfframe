// SelfFrame: see yourself on the laptop while filming with an iPhone.
// The picture comes from uxplay-windows (AirPlay receiver). SelfFrame starts it,
// keeps its borderless video window right below this transparent window and draws
// the controls and framing guides on top.
// Written for the C# 5 compiler that ships with Windows, so nothing has to be installed to build it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

[assembly: AssemblyTitle("SelfFrame")]
[assembly: AssemblyProduct("SelfFrame")]
[assembly: AssemblyDescription("See yourself on the laptop while filming with an iPhone")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace SelfFrame
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // "--demo name" shows a window of another process instead of the receiver (for development)
            string demo = args.Length == 2 && args[0] == "--demo" ? args[1] : null;
            bool first;
            using (var mutex = new Mutex(true, demo == null ? "SelfFrameApp" : "SelfFrameDemo", out first))
            {
                if (!first) { Native.BringToFront("SelfFrame"); return; }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                app.Run(new Shell(demo).Window);
                GC.KeepAlive(mutex);
            }
        }
    }

    static class Texts
    {
        public static bool Russian;
        static readonly Dictionary<string, string[]> Map = new Dictionary<string, string[]>
        {
            { "left", new[] { "Слева", "Left" } },
            { "right", new[] { "Справа", "Right" } },
            { "portrait", new[] { "Вертикально", "Portrait" } },
            { "mirror", new[] { "Зеркало", "Mirror" } },
            { "thirds", new[] { "Сетка", "Grid" } },
            { "reels", new[] { "9:16", "9:16" } },
            { "take", new[] { "Дубль", "Take" } },
            { "stop", new[] { "Стоп", "Stop" } },
            { "full", new[] { "На весь экран", "Full screen" } },
            { "fullShort", new[] { "Экран", "Full" } },
            { "pin", new[] { "Поверх", "On top" } },

            { "tipLeft", new[] { "Айфон лежит горизонтально, его верх слева", "iPhone is horizontal with its top on the left" } },
            { "tipRight", new[] { "Айфон лежит горизонтально, его верх справа. Выбери, если видишь себя вверх ногами", "iPhone is horizontal with its top on the right. Pick this if you see yourself upside down" } },
            { "tipPortrait", new[] { "Айфон стоит вертикально. Подходит и приложениям, которые поворачивают экран сами", "iPhone is upright. Also right for apps that rotate their own screen" } },
            { "tipMirror", new[] { "Показывать как в зеркале (M). На запись в айфоне не влияет", "Show a mirror image (M). The recording on the iPhone is not affected" } },
            { "tipThirds", new[] { "Сетка третей (G). Колесо мыши меняет размер, правая кнопка двигает", "Rule of thirds (G). Mouse wheel resizes it, right button moves it" } },
            { "tipReels", new[] { "Что войдёт в вертикальное видео (R)", "What fits into a vertical video (R)" } },
            { "tipTake", new[] { "Таймер дубля (пробел). Запись на айфоне включаешь сам", "Take timer (Space). Start the recording on the iPhone yourself" } },
            { "tipFull", new[] { "На весь экран (F или двойной щелчок), выход Esc", "Full screen (F or double click), Esc to leave" } },
            { "tipPin", new[] { "Держать поверх других окон (T)", "Keep above other windows (T)" } },
            { "tipRestart", new[] { "Перезапустить приёмник, если картинка застыла", "Restart the receiver if the picture froze" } },
            { "tipLanguage", new[] { "Switch to English", "Переключить на русский" } },
            { "tipMinimize", new[] { "Свернуть", "Minimize" } },
            { "tipQuit", new[] { "Закрыть. Приёмник тоже выключится", "Close. The receiver stops too" } },

            { "startingTitle", new[] { "Включаю приёмник", "Starting the receiver" } },
            { "startingLead", new[] { "Это займёт пару секунд.", "This takes a couple of seconds." } },
            { "waitingTitle", new[] { "Подключи айфон", "Connect your iPhone" } },
            { "waitingLead", new[] { "Айфон и ноутбук должны быть в одной сети Wi-Fi.", "The iPhone and the laptop must be on the same Wi-Fi." } },
            { "againTitle", new[] { "Подключи айфон ещё раз", "Connect your iPhone again" } },
            { "againLead", new[] { "Приёмник перезапущен. Если на айфоне висит старое подключение, сначала останови повтор.", "The receiver was restarted. If the iPhone still shows the old session, stop mirroring first." } },
            { "lostTitle", new[] { "Айфон отключился", "iPhone disconnected" } },
            { "lostLead", new[] { "Проверь, идёт ли ещё запись на айфоне, и подключись снова.", "Check that the iPhone is still recording, then connect again." } },
            { "missingTitle", new[] { "Нужен приёмник uxplay-windows", "uxplay-windows is required" } },
            { "missingLead", new[] { "Установи его, потом нажми «Проверить снова».", "Install it, then press Check again." } },
            { "failedTitle", new[] { "Приёмник не работает", "The receiver is not running" } },
            { "failedLead", new[] { "Он закрылся или не смог открыть сеть. Запусти его снова.", "It closed or could not open the network. Start it again." } },
            { "step1", new[] { "Открой на айфоне Пункт управления", "Open Control Center on the iPhone" } },
            { "step2", new[] { "Нажми «Повтор экрана»", "Tap Screen Mirroring" } },
            { "step3", new[] { "Выбери SelfFrame и открой камеру", "Choose SelfFrame and open the camera" } },
            { "retry", new[] { "Запустить снова", "Start again" } },
            { "check", new[] { "Проверить снова", "Check again" } },

            { "sStarting", new[] { "Запуск", "Starting" } },
            { "sWaiting", new[] { "Жду айфон", "Waiting for iPhone" } },
            { "sLive", new[] { "Айфон подключён", "iPhone connected" } },
            { "sProblem", new[] { "Нет приёмника", "No receiver" } },

            { "takeName", new[] { "дубль {0}", "take {0}" } },
            { "takeDone", new[] { "Дубль {0}: {1}", "Take {0}: {1}" } },
            { "guideHint", new[] { "Подгони сетку под картинку камеры: колесо меняет размер, правая кнопка двигает", "Fit the guide to the camera picture: wheel resizes, right button moves" } },
            { "stuck", new[] { "Картинка не меняется. Если в кадре есть движение, перезапусти приёмник", "The picture is not changing. If something moves in the shot, restart the receiver" } },
            { "stuckAction", new[] { "Перезапустить", "Restart" } }
        };
        public static string Get(string key) { return Map[key][Russian ? 0 : 1]; }
    }

    sealed class Settings
    {
        readonly string path;
        readonly Dictionary<string, string> values = new Dictionary<string, string>();
        public Settings(string file)
        {
            path = file;
            if (path == null || !File.Exists(path)) return;
            foreach (string line in File.ReadAllLines(path))
            {
                int i = line.IndexOf('=');
                if (i > 0) values[line.Substring(0, i)] = line.Substring(i + 1);
            }
        }
        public string Get(string key, string fallback) { string v; return values.TryGetValue(key, out v) ? v : fallback; }
        public bool On(string key) { return Get(key, "0") == "1"; }
        public void Set(string key, string value)
        {
            values[key] = value;
            if (path == null) return;
            try { File.WriteAllLines(path, values.Select(p => p.Key + "=" + p.Value).ToArray()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Starts and stops uxplay-windows with the options SelfFrame needs.</summary>
    sealed class Receiver
    {
        public const string ProcessName = "uxplay-windows";
        const string Beacon = "uxplay-bluetooth-beacon";
        readonly string home, args, argsBackup;
        readonly object gate = new object();
        Process process;
        int port = 35590;
        bool closed;

        public Receiver(string homeFolder)
        {
            home = homeFolder;
            string folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "leapbtw", "uxplay-windows");
            args = System.IO.Path.Combine(folder, "arguments.txt");
            argsBackup = System.IO.Path.Combine(home, "arguments.backup.txt");
        }

        public static string FindExe()
        {
            foreach (string root in new[] { Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
            {
                if (string.IsNullOrEmpty(root)) continue;
                string exe = System.IO.Path.Combine(root, "uxplay-windows", "uxplay-windows.exe");
                if (File.Exists(exe)) return exe;
            }
            return null;
        }

        public string LogFile { get { return System.IO.Path.Combine(home, "receiver.log"); } }

        public bool Alive
        {
            get { Process p = process; try { return p != null && !p.HasExited; } catch (InvalidOperationException) { return false; } }
        }

        public bool Connected
        {
            get
            {
                int p = port;
                return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections().Any(c =>
                    c.State == TcpState.Established && c.LocalEndPoint.Port >= p && c.LocalEndPoint.Port <= p + 2
                    && !IPAddress.IsLoopback(c.RemoteEndPoint.Address));
            }
        }

        public bool Start(string rotate, bool horizontal)
        {
            lock (gate)
            {
                KillAll();
                string exe = FindExe();
                if (closed || exe == null) return false;
                port = FreePort(port + 10);
                // The options go through UXPLAYRC because arguments.txt is split on every space.
                // Do not add "scrsv" or "r": release 2.0.0.1736 exits on the first and has no videoflip module for the second.
                var rc = new StringBuilder("nohold\nvsync no\n");
                rc.Append("p ").Append(port).Append('\n');
                // A tall request gives a sharper picture once it is turned on its side
                if (horizontal) rc.Append("s 1080x1920\n");
                rc.Append("vs \"d3d11videosink rotate-method=").Append(rotate).Append("\"\n");
                string rcFile = System.IO.Path.Combine(home, "receiver.rc");
                File.WriteAllText(rcFile, rc.ToString(), Encoding.ASCII);
                if (File.Exists(args) && !File.Exists(argsBackup)) File.Copy(args, argsBackup);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(args));
                File.WriteAllText(args, "-n SelfFrame -nh\n", Encoding.ASCII);

                var info = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(exe) };
                info.EnvironmentVariables["UXPLAYRC"] = rcFile;
                info.EnvironmentVariables["GST_DEBUG"] = "2,GST_PIPELINE:4";
                info.EnvironmentVariables["GST_DEBUG_NO_COLOR"] = "1";
                info.EnvironmentVariables["GST_DEBUG_FILE"] = LogFile;
                process = Process.Start(info);
                var clock = Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < 30 && Alive)
                {
                    if (Busy(port)) return true;
                    Thread.Sleep(150);
                }
                return false;
            }
        }

        public void Stop()
        {
            closed = true;
            lock (gate)
            {
                KillAll();
                // Give the receiver its own settings back
                if (File.Exists(argsBackup)) { File.Copy(argsBackup, args, true); File.Delete(argsBackup); }
            }
        }

        static void KillAll()
        {
            foreach (string name in new[] { ProcessName, Beacon })
                foreach (Process p in Process.GetProcessesByName(name))
                {
                    try { p.Kill(); p.WaitForExit(4000); }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                    finally { p.Dispose(); }
                }
        }

        static bool Busy(int p)
        {
            IPGlobalProperties net = IPGlobalProperties.GetIPGlobalProperties();
            return net.GetActiveTcpListeners().Concat(net.GetActiveUdpListeners()).Any(e => e.Port >= p && e.Port <= p + 2);
        }

        static int FreePort(int from)
        {
            for (int p = from > 36500 ? 35600 : from; p < 37000; p += 10) if (!Busy(p)) return p;
            return 35600;
        }
    }

    enum Stage { Missing, Starting, Waiting, Failed }

    sealed class Shell
    {
        public readonly Window Window;
        readonly string demo;
        readonly Settings settings;
        readonly Receiver receiver;
        readonly DispatcherTimer timer;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Stopwatch take = new Stopwatch();

        IntPtr self, video;
        Stage stage = Stage.Starting;
        string mode, waitingText = "waiting";
        bool mirror, thirds, reels, pinned, full, live, chromeShown = true, probing;
        double linkLost = -1, lastMouse, toastUntil = -1, nextProbe, lastChange;
        double streamRatio = 19.5 / 9;
        uint print;
        int takes;
        bool stuckShown;
        Point mouseAt, dragFrom;
        Rect normalBounds;
        Action toastAction;

        public Shell(string demoProcess)
        {
            demo = demoProcess;
            string home = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SelfFrame");
            Directory.CreateDirectory(home);
            settings = new Settings(demo == null ? System.IO.Path.Combine(home, "settings.ini") : null);
            receiver = new Receiver(home);

            string culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            Texts.Russian = settings.Get("language", culture == "ru" || culture == "kk" ? "ru" : "en") == "ru";
            mode = settings.Get("mode", "left");
            if (mode != "right" && mode != "portrait") mode = "left";
            mirror = settings.On("mirror"); thirds = settings.On("thirds"); reels = settings.On("reels"); pinned = settings.On("pinned");

            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                Window = (Window)XamlReader.Load(s);
            WindowChrome.SetWindowChrome(Window, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(8), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
            Wire();

            timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(250) };
            timer.Tick += delegate { Tick(); };
        }

        T Find<T>(string name) where T : class { return Window.FindName(name) as T; }
        bool Horizontal { get { return mode != "portrait"; } }

        // GStreamer names: ur-ll and ul-lr are the two diagonal flips, i.e. a quarter turn plus a mirror
        string Rotation
        {
            get
            {
                if (mode == "left") return mirror ? "ur-ll" : "90l";
                if (mode == "right") return mirror ? "ul-lr" : "90r";
                return mirror ? "horiz" : "identity";
            }
        }

        void Wire()
        {
            Click("ModeLeft", () => SetMode("left"));
            Click("ModeRight", () => SetMode("right"));
            Click("ModePortrait", () => SetMode("portrait"));
            Click("Mirror", ToggleMirror);
            Click("Thirds", () => ToggleGuide(ref thirds, "thirds"));
            Click("Reels", () => ToggleGuide(ref reels, "reels"));
            Click("Take", ToggleTake);
            Click("Full", ToggleFull);
            Click("Pin", TogglePin);
            Click("Restart", () => StartReceiver("again"));
            Click("Retry", () => StartReceiver("waiting"));
            Click("Language", ToggleLanguage);
            Click("Minimize", () => Window.WindowState = WindowState.Minimized);
            Click("Quit", () => Window.Close());
            Click("ToastAction", () => { Action a = toastAction; HideToast(); if (a != null) a(); });

            Window.SourceInitialized += delegate
            {
                self = new WindowInteropHelper(Window).Handle;
                ApplyPin();
            };
            Window.Loaded += delegate
            {
                SizeForMode(); ApplyTexts(); Refresh(); TurnPhone(false);
                Window.Activate();
                timer.Start();
                if (demo == null) StartReceiver("waiting"); else stage = Stage.Waiting;
            };
            Window.LocationChanged += delegate { PlaceVideo(); };
            Window.SizeChanged += delegate { PlaceVideo(); DrawGuides(); Layout(); };
            Window.StateChanged += delegate { ShowVideo(live && Window.WindowState != WindowState.Minimized); PlaceVideo(); };
            Window.Closing += delegate
            {
                timer.Stop();
                Window.Hide();
                Native.KeepAwake(false);
                if (demo == null) receiver.Stop();
            };
            Window.PreviewKeyDown += OnKey;

            var root = Find<Grid>("Root");
            root.MouseMove += OnMouse;
            root.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2) ToggleFull();
                else if (!full && e.LeftButton == MouseButtonState.Pressed) Window.DragMove();
            };
            root.MouseRightButtonDown += (s, e) => { if (thirds || reels) { dragFrom = e.GetPosition(root); root.CaptureMouse(); } };
            root.MouseRightButtonUp += (s, e) => { if (root.IsMouseCaptured) { root.ReleaseMouseCapture(); SaveGuide(); } };
            root.MouseWheel += (s, e) =>
            {
                if (!live || !(thirds || reels)) return;
                double[] g = Guide(); g[0] = Math.Max(0.3, Math.Min(1.6, g[0] * (e.Delta > 0 ? 1.02 : 1 / 1.02)));
                DrawGuides(); SaveGuide();
            };
        }

        void Click(string name, Action action) { Find<Button>(name).Click += (s, e) => { e.Handled = true; action(); }; }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.IsRepeat) return;
            switch (e.Key)
            {
                case Key.Space: ToggleTake(); break;
                case Key.G: ToggleGuide(ref thirds, "thirds"); break;
                case Key.R: if (Horizontal) ToggleGuide(ref reels, "reels"); break;
                case Key.M: ToggleMirror(); break;
                case Key.T: TogglePin(); break;
                case Key.F: case Key.F11: ToggleFull(); break;
                case Key.Escape: if (full) ToggleFull(); break;
                default: return;
            }
            e.Handled = true;
        }

        void OnMouse(object sender, MouseEventArgs e)
        {
            Point p = e.GetPosition(Window);
            if (p == mouseAt) return; // WPF also reports moves when only the content changed
            mouseAt = p;
            lastMouse = clock.Elapsed.TotalSeconds;
            ShowChrome(true);
            if (e.RightButton == MouseButtonState.Pressed && Find<Grid>("Root").IsMouseCaptured)
            {
                Rect pic = PictureRect(); double[] g = Guide();
                g[1] += (p.X - dragFrom.X) / pic.Width; g[2] += (p.Y - dragFrom.Y) / pic.Height;
                dragFrom = p;
                DrawGuides();
            }
        }

        // --- Commands -------------------------------------------------------
        async void StartReceiver(string text)
        {
            if (demo != null || (stage == Stage.Starting && timer.IsEnabled && receiver.Alive)) return;
            if (Receiver.FindExe() == null) { stage = Stage.Missing; Refresh(); return; }
            stage = Stage.Starting; waitingText = text;
            HideToast(); SetLive(false); video = IntPtr.Zero; Refresh();
            string rotate = Rotation; bool wide = Horizontal, ok;
            try { ok = await Task.Run(() => receiver.Start(rotate, wide)); }
            catch (IOException) { ok = false; }
            catch (UnauthorizedAccessException) { ok = false; }
            catch (System.ComponentModel.Win32Exception) { ok = false; }
            stage = ok ? Stage.Waiting : Stage.Failed;
            Refresh();
            // The position was changed while the receiver was starting
            if (ok && (rotate != Rotation || wide != Horizontal)) StartReceiver(text);
        }

        void SetMode(string value)
        {
            if (mode == value) return;
            bool shape = (value == "portrait") != (mode == "portrait");
            mode = value; settings.Set("mode", mode);
            if (shape && !full) SizeForMode();
            TurnPhone(true); Refresh(); DrawGuides();
            if (stage != Stage.Starting) StartReceiver(live ? "again" : waitingText == "lost" ? "waiting" : waitingText);
        }

        void ToggleMirror()
        {
            mirror = !mirror; settings.Set("mirror", mirror ? "1" : "0");
            Refresh();
            if (stage != Stage.Starting) StartReceiver(live ? "again" : waitingText == "lost" ? "waiting" : waitingText);
        }

        void ToggleGuide(ref bool flag, string key)
        {
            flag = !flag; settings.Set(key, flag ? "1" : "0");
            Refresh(); DrawGuides();
            if (flag && live && settings.Get("hint", "0") == "0") { settings.Set("hint", "1"); ShowToast(Texts.Get("guideHint"), null, null, 7); }
        }

        void ToggleTake()
        {
            if (take.IsRunning)
            {
                take.Stop();
                ShowToast(string.Format(Texts.Get("takeDone"), takes, Time(take.Elapsed)), null, null, 4);
            }
            else { takes++; take.Restart(); }
            Refresh();
        }

        void ToggleFull()
        {
            if (!full)
            {
                normalBounds = new Rect(Window.Left, Window.Top, Window.Width, Window.Height);
                Native.Rectangle m = Native.MonitorBounds(self);
                Matrix k = PresentationSource.FromVisual(Window).CompositionTarget.TransformFromDevice;
                Point a = k.Transform(new Point(m.Left, m.Top)), b = k.Transform(new Point(m.Right, m.Bottom));
                full = true;
                Window.ResizeMode = ResizeMode.NoResize;
                SetBounds(new Rect(a, b));
            }
            else
            {
                full = false;
                Window.ResizeMode = ResizeMode.CanResize;
                SetBounds(normalBounds);
            }
            Refresh();
        }

        void TogglePin() { pinned = !pinned; settings.Set("pinned", pinned ? "1" : "0"); ApplyPin(); Refresh(); }

        void ApplyPin()
        {
            Window.Topmost = pinned;
            if (video != IntPtr.Zero) Native.SetTopmost(video, pinned);
            PlaceVideo();
        }

        void ToggleLanguage()
        {
            Texts.Russian = !Texts.Russian; settings.Set("language", Texts.Russian ? "ru" : "en");
            ApplyTexts(); Refresh();
        }

        // --- Main loop ------------------------------------------------------
        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds;
            if (stage == Stage.Waiting)
            {
                if (demo == null && !receiver.Alive) { stage = Stage.Failed; SetLive(false); video = IntPtr.Zero; Refresh(); }
                else
                {
                    IntPtr found = Native.FindVideo(demo ?? Receiver.ProcessName, self);
                    if (found != IntPtr.Zero && found != video) Adopt(found);
                    if (video != IntPtr.Zero && !Native.IsWindow(video)) video = IntPtr.Zero;
                    bool linked = video != IntPtr.Zero && (demo != null || receiver.Connected);
                    if (linked) { linkLost = -1; if (!live) SetLive(true); }
                    else if (live)
                    {
                        if (linkLost < 0) linkLost = now;
                        else if (now - linkLost > 1.5) { waitingText = "lost"; SetLive(false); Refresh(); }
                    }
                }
            }
            if (live && Window.WindowState != WindowState.Minimized)
            {
                if (!Native.IsRightBelow(self, video)) PlaceVideo();
                Probe(now);
            }
            bool overBar = Find<Border>("Bar").IsMouseOver || Find<Border>("TopRight").IsMouseOver;
            if (live && chromeShown && !overBar && now - lastMouse > 2.5) ShowChrome(false);
            if (take.IsRunning) Find<TextBlock>("TakeTime").Text = Time(take.Elapsed);
            if (toastUntil >= 0 && now > toastUntil) HideToast();
        }

        void Adopt(IntPtr window)
        {
            video = window;
            Native.MakeBorderless(video);
            Native.SetTopmost(video, pinned);
            PlaceVideo();
        }

        void SetLive(bool value)
        {
            if (live == value) return;
            live = value; linkLost = -1; stuckShown = false;
            double now = clock.Elapsed.TotalSeconds;
            lastChange = now; nextProbe = now + 2; lastMouse = now;
            if (live) { ReadStreamSize(); PlaceVideo(); }
            ShowVideo(live && Window.WindowState != WindowState.Minimized);
            Find<Grid>("Welcome").Visibility = live ? Visibility.Collapsed : Visibility.Visible;
            if (!live) { ShowChrome(true); HideToast(); }
            Native.KeepAwake(live);
            DrawGuides(); Refresh();
        }

        void ShowVideo(bool visible) { if (video != IntPtr.Zero) Native.Show(video, visible); }

        void PlaceVideo()
        {
            if (video == IntPtr.Zero || self == IntPtr.Zero || Window.WindowState == WindowState.Minimized) return;
            Native.PlaceBelow(video, self);
        }

        /// <summary>The receiver log mentions the size of the stream, which gives the iPhone's proportions.</summary>
        void ReadStreamSize()
        {
            if (demo != null) return;
            try
            {
                using (var f = new FileStream(receiver.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(f))
                {
                    MatchCollection all = Regex.Matches(r.ReadToEnd(), @"width=\(int\)(\d+), height=\(int\)(\d+)");
                    if (all.Count == 0) return;
                    double w = double.Parse(all[all.Count - 1].Groups[1].Value), h = double.Parse(all[all.Count - 1].Groups[2].Value);
                    if (w > 0 && h > 0) streamRatio = Math.Max(w, h) / Math.Min(w, h);
                }
            }
            catch (IOException) { }
        }

        /// <summary>Every two seconds compares a fingerprint of the picture to notice a freeze. Nothing is stored.</summary>
        async void Probe(double now)
        {
            if (probing || now < nextProbe) return;
            probing = true; nextProbe = now + 2;
            IntPtr target = video;
            uint value = await Task.Run(() => Native.Fingerprint(target));
            probing = false;
            if (!live || target != video || value == 0) return;
            now = clock.Elapsed.TotalSeconds;
            if (value != print) { print = value; lastChange = now; if (stuckShown) { stuckShown = false; HideToast(); } }
            else if (!stuckShown && now - lastChange > 9)
            {
                stuckShown = true;
                ShowToast(Texts.Get("stuck"), Texts.Get("stuckAction"), () => StartReceiver("again"), 600);
            }
        }

        // --- View -----------------------------------------------------------
        void ApplyTexts()
        {
            Action<string, string, string> tool = (name, text, tip) => { Find<TextBlock>(name + "Text").Text = Texts.Get(text); Find<Button>(name).ToolTip = Texts.Get(tip); };
            tool("ModeLeft", "left", "tipLeft"); tool("ModeRight", "right", "tipRight"); tool("ModePortrait", "portrait", "tipPortrait");
            tool("Mirror", "mirror", "tipMirror"); tool("Thirds", "thirds", "tipThirds"); tool("Reels", "reels", "tipReels");
            tool("Take", "take", "tipTake"); tool("Full", "fullShort", "tipFull"); tool("Pin", "pin", "tipPin");
            Find<Button>("Restart").ToolTip = Texts.Get("tipRestart");
            Find<Button>("Language").ToolTip = Texts.Get("tipLanguage");
            Find<Button>("Language").Content = Texts.Russian ? "EN" : "RU";
            Find<Button>("Minimize").ToolTip = Texts.Get("tipMinimize");
            Find<Button>("Quit").ToolTip = Texts.Get("tipQuit");
            for (int i = 1; i <= 3; i++) Find<TextBlock>("Step" + i).Text = Texts.Get("step" + i);
        }

        void Refresh()
        {
            Action<string, bool> on = (name, value) => Find<Button>(name).Tag = value ? "on" : "";
            on("ModeLeft", mode == "left"); on("ModeRight", mode == "right"); on("ModePortrait", mode == "portrait");
            on("Mirror", mirror); on("Thirds", thirds); on("Reels", reels && Horizontal); on("Full", full); on("Pin", pinned);
            Find<Button>("Reels").IsEnabled = Horizontal;

            string text = stage == Stage.Missing ? "missing" : stage == Stage.Failed ? "failed" : stage == Stage.Starting ? "starting" : waitingText;
            Find<TextBlock>("Headline").Text = Texts.Get(text + "Title");
            Find<TextBlock>("Lead").Text = Texts.Get(text + "Lead");
            bool problem = stage == Stage.Missing || stage == Stage.Failed;
            Find<StackPanel>("Steps").Visibility = stage == Stage.Waiting ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("Retry").Visibility = problem ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("Retry").Content = Texts.Get(stage == Stage.Missing ? "check" : "retry");

            Find<TextBlock>("StatusText").Text = Texts.Get(live ? "sLive" : problem ? "sProblem" : stage == Stage.Starting ? "sStarting" : "sWaiting");
            Find<Ellipse>("StatusDot").Fill = new SolidColorBrush(live ? Color.FromRgb(0x5B, 0xD6, 0x8A) : problem ? Color.FromRgb(0xFF, 0x45, 0x3A) : Color.FromRgb(0xFF, 0xC8, 0x3D));

            bool rolling = take.IsRunning;
            Find<Border>("TakeBadge").Visibility = rolling ? Visibility.Visible : Visibility.Collapsed;
            Find<TextBlock>("TakeTime").Text = Time(take.Elapsed);
            Find<TextBlock>("TakeName").Text = string.Format(Texts.Get("takeName"), takes);
            Find<TextBlock>("TakeText").Text = Texts.Get(rolling ? "stop" : "take");
            Find<Border>("TakeMark").CornerRadius = new CornerRadius(rolling ? 2 : 5.5);
            Layout();
        }

        void Layout()
        {
            double w = Window.ActualWidth, h = Window.ActualHeight;
            if (w <= 0) return;
            Find<Grid>("PhoneArt").Visibility = w > 880 && h > 470 ? Visibility.Visible : Visibility.Collapsed;
            Find<TextBlock>("Headline").FontSize = w < 620 ? 30 : 42;
            Find<System.Windows.Shapes.Rectangle>("Divider").Visibility = w < 760 ? Visibility.Collapsed : Visibility.Visible;
            // In a narrow window the badge would cover the status and the buttons
            Find<Border>("TakeBadge").Margin = new Thickness(0, w < 620 ? 58 : 14, 0, 0);
        }

        void TurnPhone(bool animated)
        {
            double angle = mode == "left" ? -90 : mode == "right" ? 90 : 0;
            Turn(Find<RotateTransform>("PhoneTurn"), angle, animated);
            Turn(Find<RotateTransform>("PersonTurn"), -angle, animated);
        }

        static void Turn(RotateTransform t, double angle, bool animated)
        {
            bool move = animated && SystemParameters.ClientAreaAnimation;
            t.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(angle, TimeSpan.FromMilliseconds(move ? 320 : 0)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
        }

        void ShowChrome(bool show)
        {
            if (chromeShown == show) return;
            chromeShown = show;
            var chrome = Find<Grid>("Chrome");
            chrome.IsHitTestVisible = show;
            Fade(chrome, show ? 1 : 0);
            Window.Cursor = show || !full ? Cursors.Arrow : Cursors.None;
        }

        static void Fade(UIElement element, double to)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 180 : 0));
            Timeline.SetDesiredFrameRate(a, 30);
            element.BeginAnimation(UIElement.OpacityProperty, a);
        }

        void ShowToast(string text, string action, Action run, double seconds)
        {
            Find<TextBlock>("ToastText").Text = text;
            var button = Find<Button>("ToastAction");
            button.Visibility = action == null ? Visibility.Collapsed : Visibility.Visible;
            button.Content = action;
            toastAction = run;
            toastUntil = clock.Elapsed.TotalSeconds + seconds;
            Find<Border>("Toast").Visibility = Visibility.Visible;
        }

        void HideToast() { toastUntil = -1; toastAction = null; Find<Border>("Toast").Visibility = Visibility.Collapsed; }

        static string Time(TimeSpan t) { return string.Format("{0:00}:{1:00}", (int)t.TotalMinutes, t.Seconds); }

        // --- Window size ----------------------------------------------------
        void SizeForMode()
        {
            Rect area = SystemParameters.WorkArea;
            double w, h;
            if (Horizontal) { w = area.Width * 0.74; h = w / streamRatio; }
            else { h = area.Height * 0.94; w = Math.Max(Window.MinWidth, h / streamRatio); }
            SetBounds(new Rect(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h));
        }

        /// <summary>Moves and resizes in one step, so the video below follows once instead of four times.</summary>
        void SetBounds(Rect r)
        {
            Matrix k = PresentationSource.FromVisual(Window).CompositionTarget.TransformToDevice;
            Point a = k.Transform(r.TopLeft), b = k.Transform(r.BottomRight);
            Native.Move(self, (int)Math.Round(a.X), (int)Math.Round(a.Y), (int)Math.Round(b.X - a.X), (int)Math.Round(b.Y - a.Y));
        }

        // --- Framing guides -------------------------------------------------
        readonly Dictionary<string, double[]> guides = new Dictionary<string, double[]>();

        /// <summary>Scale and offset of the guide for the current position, adjusted by the user.</summary>
        double[] Guide()
        {
            double[] g;
            if (guides.TryGetValue(mode, out g)) return g;
            g = new double[] { 1, 0, 0 };
            string[] parts = settings.Get("guide." + mode, "").Split(';');
            double a, b, c;
            if (parts.Length == 3 && Num(parts[0], out a) && Num(parts[1], out b) && Num(parts[2], out c)) g = new[] { a, b, c };
            return guides[mode] = g;
        }

        static bool Num(string s, out double v) { return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }
        void SaveGuide() { settings.Set("guide." + mode, string.Join(";", Guide().Select(v => v.ToString("0.####", CultureInfo.InvariantCulture)).ToArray())); }

        static Rect Fit(Rect box, double ratio)
        {
            double w = Math.Min(box.Width, box.Height * ratio), h = w / ratio;
            return new Rect(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        }

        Rect PictureRect() { return Fit(new Rect(0, 0, Math.Max(1, Window.ActualWidth), Math.Max(1, Window.ActualHeight)), Horizontal ? streamRatio : 1 / streamRatio); }

        void DrawGuides()
        {
            var canvas = Find<Canvas>("Guides");
            canvas.Children.Clear();
            if (!live || !(thirds || (reels && Horizontal))) return;
            Rect pic = PictureRect(), f = Fit(pic, Horizontal ? 16.0 / 9 : 9.0 / 16);
            double[] g = Guide();
            double w = f.Width * g[0], h = f.Height * g[0];
            f = new Rect(f.X + (f.Width - w) / 2 + g[1] * pic.Width, f.Y + (f.Height - h) / 2 + g[2] * pic.Height, w, h);

            if (reels && Horizontal)
            {
                Rect c = Fit(f, 9.0 / 16);
                var shade = new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0));
                Box(canvas, new Rect(f.X, f.Y, c.X - f.X, f.Height), shade, null);
                Box(canvas, new Rect(c.Right, f.Y, f.Right - c.Right, f.Height), shade, null);
                Box(canvas, c, null, new SolidColorBrush(Color.FromRgb(0xFF, 0xC8, 0x3D)));
            }
            if (thirds)
            {
                for (int i = 1; i <= 2; i++)
                {
                    double x = f.X + f.Width * i / 3, y = f.Y + f.Height * i / 3;
                    GuideLine(canvas, x, f.Y, x, f.Bottom);
                    GuideLine(canvas, f.X, y, f.Right, y);
                }
                Box(canvas, f, null, new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)));
            }
        }

        static void Box(Canvas canvas, Rect r, Brush fill, Brush stroke)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            var s = new System.Windows.Shapes.Rectangle { Width = r.Width, Height = r.Height, Fill = fill, Stroke = stroke, StrokeThickness = stroke == null ? 0 : 1.5 };
            Canvas.SetLeft(s, r.X); Canvas.SetTop(s, r.Y);
            canvas.Children.Add(s);
        }

        static void GuideLine(Canvas canvas, double x1, double y1, double x2, double y2)
        {
            // A dark line under the white one keeps the grid readable on a bright background
            canvas.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)), StrokeThickness = 3 });
            canvas.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = new SolidColorBrush(Color.FromArgb(0xCC, 255, 255, 255)), StrokeThickness = 1 });
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Rectangle { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo { public int Size; public Rectangle Monitor, Work; public int Flags; }
        delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rectangle r);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo i);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, int f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);

        const uint NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 0x10, FrameChanged = 0x20, Async = 0x4000;

        [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList { void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); void ActivateTab(IntPtr h); void SetActiveAlt(IntPtr h); }
        [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
        class TaskbarList { }

        static string ProcessOf(IntPtr h)
        {
            uint pid; GetWindowThreadProcessId(h, out pid);
            IntPtr p = OpenProcess(0x1000, false, pid);
            if (p == IntPtr.Zero) return "";
            try { var s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageName(p, 0, s, ref n) ? System.IO.Path.GetFileNameWithoutExtension(s.ToString()) : ""; }
            finally { CloseHandle(p); }
        }

        public static IntPtr FindVideo(string process, IntPtr self)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                if (h == self || !IsWindowVisible(h)) return true;
                var cls = new StringBuilder(128); GetClassName(h, cls, 128);
                string c = cls.ToString();
                // Skip the receiver's own tray and message windows
                if (c.StartsWith("Qt") || c == "#32770" || !string.Equals(ProcessOf(h), process, StringComparison.OrdinalIgnoreCase)) return true;
                Rectangle r; GetWindowRect(h, out r);
                if (r.Right - r.Left < 100 || r.Bottom - r.Top < 100) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        public static void MakeBorderless(IntPtr h)
        {
            SetWindowLong(h, -16, (GetWindowLong(h, -16) & ~0x00CF0000) | unchecked((int)0x80000000));
            int square = 1; DwmSetWindowAttribute(h, 33, ref square, 4);
            int none = unchecked((int)0xFFFFFFFE); DwmSetWindowAttribute(h, 34, ref none, 4);
            SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoZOrder | NoActivate | FrameChanged | Async);
            try { var t = (ITaskbarList)new TaskbarList(); t.HrInit(); t.DeleteTab(h); } catch (COMException) { }
        }

        public static void SetTopmost(IntPtr h, bool on) { SetWindowPos(h, new IntPtr(on ? -1 : -2), 0, 0, 0, 0, NoSize | NoMove | NoActivate | Async); }

        public static void PlaceBelow(IntPtr h, IntPtr above)
        {
            Rectangle r; GetWindowRect(above, out r);
            SetWindowPos(h, above, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, NoActivate | Async);
        }

        public static void Move(IntPtr h, int x, int y, int w, int t) { SetWindowPos(h, IntPtr.Zero, x, y, w, t, NoZOrder | NoActivate); }

        public static bool IsRightBelow(IntPtr above, IntPtr h)
        {
            IntPtr n = above;
            while ((n = GetWindow(n, 2)) != IntPtr.Zero)
            {
                int cloaked;
                if (!IsWindowVisible(n) || (DwmGetWindowAttribute(n, 14, out cloaked, 4) == 0 && cloaked != 0)) continue;
                return n == h;
            }
            return false;
        }

        public static void Show(IntPtr h, bool on) { ShowWindowAsync(h, on ? 8 : 0); }

        public static Rectangle MonitorBounds(IntPtr h)
        {
            var i = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            GetMonitorInfo(MonitorFromWindow(h, 2), ref i);
            return i.Monitor;
        }

        public static void BringToFront(string title)
        {
            IntPtr h = FindWindow(null, title);
            if (h == IntPtr.Zero) return;
            ShowWindowAsync(h, 9);
            SetForegroundWindow(h);
        }

        public static void KeepAwake(bool on) { SetThreadExecutionState(on ? 0x80000003 : 0x80000000); }

        public static uint Fingerprint(IntPtr h)
        {
            Rectangle r;
            if (!GetWindowRect(h, out r)) return 0;
            int w = r.Right - r.Left, t = r.Bottom - r.Top;
            if (w < 10 || t < 10) return 0;
            using (var b = new System.Drawing.Bitmap(w, t, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                using (var g = System.Drawing.Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
                BitmapData d = b.LockBits(new System.Drawing.Rectangle(0, 0, w, t), ImageLockMode.ReadOnly, b.PixelFormat);
                uint hash = 2166136261;
                unchecked { for (int i = 0; i < w * t; i += 37) hash = (hash ^ (uint)Marshal.ReadInt32(d.Scan0, i * 4)) * 16777619; }
                b.UnlockBits(d);
                return hash == 0 ? 1 : hash;
            }
        }
    }
}
