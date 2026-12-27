using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Net;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RealmeRecoveryTool
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public sealed class MainForm : Form
    {
        private readonly TextBox log = new TextBox();
        private readonly Label status = new Label();
        private string adbPath;
        private string fastbootPath;
        private readonly ProgressBar installProgress = new ProgressBar();
        private readonly Label installStatus = new Label();
        private Button installButton;
        private Button stopButton;
        private BackgroundWorker installWorker;
        private const string PlatformToolsUrl = "https://dl.google.com/android/repository/platform-tools-latest-windows.zip";

        public MainForm()
        {
            Text = "Realme Recovery Tool — проверка подключения";
            MinimumSize = new Size(720, 650);
            Size = new Size(800, 730);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(245, 246, 250);
            Font = new Font("Segoe UI", 9F);

            Label title = new Label();
            title.Text = "Проверка телефона";
            title.Font = new Font("Segoe UI", 17F, FontStyle.Bold);
            title.SetBounds(20, 15, 650, 38);
            Controls.Add(title);

            status.Text = "Статус: проверка ещё не выполнялась";
            status.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            status.SetBounds(22, 62, 690, 28);
            Controls.Add(status);

            AddButton("Проверить подключение", 20, 105, 210, 42, delegate { CheckConnection(); });
            AddButton("Перезагрузить Android", 240, 105, 210, 42, delegate { RunAdb("reboot"); });
            AddButton("Открыть Recovery", 460, 105, 210, 42, delegate { RunAdb("reboot recovery"); });
            AddButton("Открыть Fastboot", 20, 157, 210, 42, delegate { RunAdb("reboot bootloader"); });
            AddButton("Выйти из Recovery", 240, 157, 210, 42, delegate { ExitRecovery(); });
            AddButton("Выйти из Fastboot", 460, 157, 210, 42, delegate { ExitFastboot(); });

            AddButton("Диагностика Recovery Loop", 20, 209, 260, 42, delegate { DiagnoseRecoveryLoop(); });
            AddButton("Восстановление при залипании", 300, 209, 340, 42, delegate { DiagnoseStuckButtons(); });

            installStatus.Text = "ADB/Fastboot: подготовка...";
            installStatus.SetBounds(22, 258, 700, 22);
            Controls.Add(installStatus);

            installProgress.SetBounds(22, 283, 710, 22);
            installProgress.Minimum = 0;
            installProgress.Maximum = 100;
            installProgress.Value = 0;
            Controls.Add(installProgress);

            installButton = new Button();
            installButton.Text = "Установить / продолжить";
            installButton.SetBounds(22, 312, 190, 34);
            installButton.Click += delegate { StartPlatformToolsInstall(); };
            Controls.Add(installButton);

            stopButton = new Button();
            stopButton.Text = "Остановить загрузку";
            stopButton.SetBounds(222, 312, 180, 34);
            stopButton.Enabled = false;
            stopButton.Click += delegate { StopPlatformToolsInstall(); };
            Controls.Add(stopButton);

            Label note = new Label();
            note.Text = "Диагностика только читает состояние подключения и свойства системы — ничего не прошивает и не стирает.";
            note.SetBounds(22, 352, 710, 28);
            Controls.Add(note);

            log.Multiline = true;
            log.ReadOnly = true;
            log.ScrollBars = ScrollBars.Vertical;
            log.Font = new Font("Consolas", 9F);
            log.BackColor = Color.White;
            log.SetBounds(20, 385, 740, 300);
            log.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(log);

            Log("Проверяю Android Platform-Tools...");
            if (FindTool("adb.exe") != null && FindTool("fastboot.exe") != null)
            {
                installStatus.Text = "ADB/Fastboot уже установлены.";
                installProgress.Value = 100;
                installButton.Enabled = false;
                Log("ADB и Fastboot уже установлены.");
            }
            else
            {
                installStatus.Text = "Готово к автоматической загрузке официальных Platform-Tools.";
                Shown += delegate { StartPlatformToolsInstall(); };
            }
            Log("Подключите телефон USB-кабелем, разблокируйте его и подтвердите запрос «Разрешить USB-отладку».");
        }

        private void AddButton(string caption, int x, int y, int w, int h, Action action)
        {
            Button b = new Button();
            b.Text = caption;
            b.SetBounds(x, y, w, h);
            b.Click += delegate { action(); };
            Controls.Add(b);
        }

        private void Log(string value)
        {
            log.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + value + Environment.NewLine);
        }

        private string GetToolsDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RealmeRecoveryTool",
                "platform-tools");
        }

        private string GetPartialZipPath()
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RealmeRecoveryTool");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "platform-tools-latest-windows.zip.part");
        }

        private void StartPlatformToolsInstall()
        {
            if (installWorker != null && installWorker.IsBusy) return;

            if (File.Exists(Path.Combine(GetToolsDirectory(), "adb.exe")) &&
                File.Exists(Path.Combine(GetToolsDirectory(), "fastboot.exe")))
            {
                installStatus.Text = "ADB/Fastboot уже установлены.";
                installProgress.Value = 100;
                installButton.Enabled = false;
                stopButton.Enabled = false;
                return;
            }

            installWorker = new BackgroundWorker();
            installWorker.WorkerReportsProgress = true;
            installWorker.WorkerSupportsCancellation = true;
            installWorker.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                BackgroundWorker worker = (BackgroundWorker)sender;
                DownloadAndInstallPlatformTools(worker, e);
            };
            installWorker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
            {
                int value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
                installProgress.Value = value;
                if (e.UserState != null) installStatus.Text = Convert.ToString(e.UserState);
            };
            installWorker.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e)
            {
                installButton.Enabled = true;
                stopButton.Enabled = false;

                if (e.Cancelled)
                {
                    installStatus.Text = "Загрузка остановлена. Можно продолжить с того же места.";
                    Log("Загрузка остановлена пользователем. Частичный файл сохранён для продолжения.");
                }
                else if (e.Error != null)
                {
                    installStatus.Text = "Не удалось установить Platform-Tools. Можно повторить попытку.";
                    Log("Ошибка установки Platform-Tools: " + e.Error.Message);
                    MessageBox.Show("Не удалось установить ADB/Fastboot:\n" + e.Error.Message +
                        "\n\nНажмите «Установить / продолжить», чтобы повторить попытку.",
                        "Ошибка установки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    installProgress.Value = 100;
                    installStatus.Text = "ADB и Fastboot установлены.";
                    installButton.Enabled = false;
                    Log("ADB и Fastboot успешно установлены.");
                    adbPath = FindTool("adb.exe");
                    fastbootPath = FindTool("fastboot.exe");
                }
            };

            installButton.Enabled = false;
            stopButton.Enabled = true;
            installStatus.Text = "Подключение к серверу Google...";
            Log("Начинаю загрузку официальных Android Platform-Tools. Загрузку можно остановить и продолжить.");
            installWorker.RunWorkerAsync();
        }

        private void StopPlatformToolsInstall()
        {
            if (installWorker != null && installWorker.IsBusy)
            {
                stopButton.Enabled = false;
                installStatus.Text = "Останавливаю загрузку и сохраняю уже скачанные данные...";
                installWorker.CancelAsync();
            }
        }

        private void DownloadAndInstallPlatformTools(BackgroundWorker worker, DoWorkEventArgs e)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string partialZip = GetPartialZipPath();
            long existing = File.Exists(partialZip) ? new FileInfo(partialZip).Length : 0;

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(PlatformToolsUrl);
            request.UserAgent = "RealmeRecoveryTool";
            request.AllowAutoRedirect = true;
            if (existing > 0) request.AddRange(existing);

            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            {
                bool append = existing > 0 && response.StatusCode == HttpStatusCode.PartialContent;
                if (!append) existing = 0;

                long responseLength = response.ContentLength;
                long totalLength = responseLength > 0 ? existing + responseLength : -1;
                long downloaded = existing;
                byte[] buffer = new byte[64 * 1024];

                using (Stream input = response.GetResponseStream())
                using (FileStream output = new FileStream(partialZip,
                    append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (worker.CancellationPending)
                        {
                            output.Flush();
                            e.Cancel = true;
                            return;
                        }

                        output.Write(buffer, 0, read);
                        downloaded += read;

                        int percent = totalLength > 0
                            ? (int)Math.Min(99, downloaded * 100L / totalLength)
                            : 0;
                        string progressText = totalLength > 0
                            ? "Скачивание: " + percent + "% (" + FormatBytes(downloaded) + " из " + FormatBytes(totalLength) + ")"
                            : "Скачивание: " + FormatBytes(downloaded);
                        worker.ReportProgress(percent, progressText);
                    }
                }
            }

            if (worker.CancellationPending)
            {
                e.Cancel = true;
                return;
            }

            worker.ReportProgress(99, "Распаковка ADB и Fastboot...");
            string toolsDir = GetToolsDirectory();
            string toolsParent = Path.GetDirectoryName(toolsDir);
            Directory.CreateDirectory(toolsParent);

            using (FileStream stream = File.OpenRead(partialZip))
            using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                string root = Path.GetFullPath(toolsParent) + Path.DirectorySeparatorChar;
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (worker.CancellationPending)
                    {
                        e.Cancel = true;
                        return;
                    }

                    string normalized = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    string prefix = "platform-tools" + Path.DirectorySeparatorChar;
                    if (!normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string relative = normalized.Substring(prefix.Length);
                    if (String.IsNullOrEmpty(relative)) continue;

                    string destination = Path.GetFullPath(Path.Combine(toolsParent, "platform-tools", relative));
                    if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("В архиве обнаружен недопустимый путь.");

                    if (String.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(destination);
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        entry.ExtractToFile(destination, true);
                    }
                }
            }

            if (!File.Exists(Path.Combine(toolsDir, "adb.exe")) ||
                !File.Exists(Path.Combine(toolsDir, "fastboot.exe")))
                throw new FileNotFoundException("В архиве Google не найдены adb.exe и fastboot.exe.");

            try { File.Delete(partialZip); } catch { }
            worker.ReportProgress(100, "ADB и Fastboot установлены.");
        }

        private string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024L)
                return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " МБ";
            return (bytes / 1024.0).ToString("0.0") + " КБ";
        }

        private string FindTool(string name)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = {
                Path.Combine(baseDir, name),
                Path.Combine(baseDir, "platform-tools", name),
                Path.Combine(GetToolsDirectory(), name)
            };
            foreach (string candidate in candidates)
                if (File.Exists(candidate)) return candidate;
            return null;
        }

        private string RunProcess(string file, string args, int timeout)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = file;
            info.Arguments = args;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            using (Process p = Process.Start(info))
            {
                StringBuilder output = new StringBuilder();
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) output.AppendLine(e.Data); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) output.AppendLine(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeout))
                {
                    try { p.Kill(); } catch { }
                    throw new Exception("Превышено время ожидания команды.");
                }
                p.WaitForExit();
                return output.ToString().Trim();
            }
        }

        private void CheckConnection()
        {
            log.Clear();
            adbPath = FindTool("adb.exe");
            fastbootPath = FindTool("fastboot.exe");
            Log("Проверяю наличие ADB и Fastboot...");
            if (adbPath == null) Log("ADB не найден. Поместите adb.exe рядом с EXE или в platform-tools.");
            else Log("ADB найден: " + adbPath);
            if (fastbootPath == null) Log("Fastboot не найден. Проверка Fastboot будет недоступна.");
            else Log("Fastboot найден: " + fastbootPath);

            try
            {
                Log("Проверка USB-устройств Windows...");
                int usbCount = 0;
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, Status, PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB%'"))
                using (ManagementObjectCollection devices = searcher.Get())
                {
                    foreach (ManagementObject device in devices)
                    {
                        string name = Convert.ToString(device["Name"]);
                        if (!String.IsNullOrEmpty(name) && (name.ToLower().Contains("android") || name.ToLower().Contains("realme") || name.ToLower().Contains("adb")))
                        {
                            usbCount++;
                            Log("USB: " + name + " | " + Convert.ToString(device["Status"]));
                        }
                    }
                }
                Log("Найдено USB-устройств с названием Android/Realme/ADB: " + usbCount);
            }
            catch (Exception ex) { Log("Проверка Windows USB: " + ex.Message); }

            bool adbReady = false;
            if (adbPath != null)
            {
                try
                {
                    string result = RunProcess(adbPath, "devices -l", 15000);
                    Log("Результат ADB devices -l:");
                    Log(String.IsNullOrEmpty(result) ? "(пустой ответ)" : result);
                    if (Regex.IsMatch(result, @"(?m)^\S+\s+device(\s|$)")) adbReady = true;
                    else if (result.Contains("unauthorized")) Log("Телефон обнаружен, но не авторизован: подтвердите RSA-запрос на экране.");
                    else if (result.Contains("offline")) Log("Телефон виден, но находится в состоянии offline. Переподключите USB.");
                    else Log("ADB не видит авторизованный телефон. Проверьте USB-отладку и кабель.");
                }
                catch (Exception ex) { Log("Ошибка ADB: " + ex.Message); }
            }

            if (fastbootPath != null)
            {
                try
                {
                    string result = RunProcess(fastbootPath, "devices", 10000);
                    Log("Результат Fastboot devices: " + (String.IsNullOrEmpty(result) ? "устройства не найдены" : result));
                }
                catch (Exception ex) { Log("Ошибка Fastboot: " + ex.Message); }
            }

            status.Text = adbReady ? "Статус: телефон подключён и авторизован (ADB)" : "Статус: ADB-подключение не подтверждено";
            status.ForeColor = adbReady ? Color.DarkGreen : Color.DarkRed;
        }

        private void DiagnoseStuckButtons()
        {
            log.Clear();
            Log("=== Восстановление при залипании кнопок ===");
            Log("Проверка только читает доступные сведения. Она не отключает кнопки, не меняет разделы и не стирает данные.");

            string adb = FindTool("adb.exe");
            string fastboot = FindTool("fastboot.exe");
            bool adbReady = false;
            bool fastbootReady = false;

            if (adb != null)
            {
                try
                {
                    string devices = RunProcess(adb, "devices -l", 12000);
                    Log("ADB devices -l: " + (String.IsNullOrEmpty(devices) ? "(нет вывода)" : devices));
                    adbReady = Regex.IsMatch(devices, @"(?m)^\\S+\\s+device(\\s|$)");
                    if (!adbReady && devices.Contains("unauthorized"))
                        Log("ADB обнаружил телефон, но доступ не подтверждён на экране Android.");
                }
                catch (Exception ex) { Log("ADB: " + ex.Message); }
            }
            else Log("ADB не найден.");

            if (fastboot != null)
            {
                try
                {
                    string devices = RunProcess(fastboot, "devices", 10000);
                    fastbootReady = !String.IsNullOrEmpty(devices);
                    Log("Fastboot devices: " + (fastbootReady ? devices : "устройство не обнаружено"));
                }
                catch (Exception ex) { Log("Fastboot: " + ex.Message); }
            }
            else Log("Fastboot не найден.");

            if (adbReady)
            {
                ReadAdbProperty(adb, "ro.bootmode");
                ReadAdbProperty(adb, "sys.boot_completed");
                try
                {
                    string capabilities = RunProcess(adb, "shell getevent -lp", 10000);
                    Log("Сведения о доступных устройствах ввода (getevent -lp):");
                    Log(String.IsNullOrEmpty(capabilities) ? "(пустой ответ)" : capabilities);
                    if (capabilities.IndexOf("permission denied", StringComparison.OrdinalIgnoreCase) >= 0)
                        Log("Android запретил чтение событий ввода; это ограничение прав, а не доказательство неисправности.");
                }
                catch (Exception ex) { Log("Не удалось прочитать устройства ввода: " + ex.Message); }

                DialogResult sample = MessageBox.Show(
                    "ADB доступен. Для короткой проверки событий нажмите «Да», затем в течение 7 секунд по одному разу нажмите Volume Up и Volume Down.\n\nПроверка только читает события и автоматически остановится.",
                    "Проверка кнопок", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (sample == DialogResult.Yes)
                {
                    try
                    {
                        string events = RunProcessCaptureWindow(adb, "shell getevent -lt", 7000);
                        Log("События ввода за время проверки:");
                        Log(String.IsNullOrEmpty(events) ? "(события не получены; Android мог запретить доступ или кнопки не передали событие)" : events);
                    }
                    catch (Exception ex) { Log("Проверка событий ввода: " + ex.Message); }
                }
            }
            else if (fastbootReady)
            {
                Log("Телефон доступен только в Fastboot. В этом режиме Android-события кнопок обычно недоступны.");
                ReadFastbootVariable(fastboot, "product");
            }
            else
            {
                Log("Телефон не доступен через авторизованный ADB или Fastboot.");
                Log("Если экран Recovery открыт, штатное Recovery может не предоставлять ADB. Это не означает, что телефон сломан.");
            }

            Log("=== Что делать дальше ===");
            Log("Если кнопка физически зажата, программная команда из Android не гарантирует блокировку её сигнала на раннем этапе загрузки.");
            Log("Если ADB доступен и Android загружается, проверьте вывод событий выше. Если доступ запрещён, инструмент не пытается обходить это ограничение.");
            Log("Для выхода используйте отдельные штатные кнопки «Выйти из Recovery» или «Выйти из Fastboot»; они требуют подтверждения.");
            Log("Не используйте Wipe data / Factory reset и не запускайте прошивку наугад.");
            status.Text = "Статус: диагностика кнопок завершена (без изменений телефона)";
            status.ForeColor = Color.DarkBlue;
        }

        private string RunProcessCaptureWindow(string file, string args, int timeout)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = file;
            info.Arguments = args;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            using (Process p = Process.Start(info))
            {
                StringBuilder output = new StringBuilder();
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) output.AppendLine(e.Data); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) output.AppendLine(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeout))
                {
                    try { p.Kill(); } catch { }
                }
                p.WaitForExit();
                return output.ToString().Trim();
            }
        }

        private void DiagnoseRecoveryLoop()
        {
            log.Clear();
            Log("=== Диагностика повторного входа в Recovery ===");
            Log("Режим диагностики: только чтение. Команды сброса, прошивки и разблокировки не выполняются.");

            string adb = FindTool("adb.exe");
            string fastboot = FindTool("fastboot.exe");
            bool adbDevice = false;
            bool fastbootDevice = false;

            if (adb == null)
            {
                Log("ADB: adb.exe не найден. Положите официальный adb.exe рядом с программой или в platform-tools.");
            }
            else
            {
                try
                {
                    string devices = RunProcess(adb, "devices -l", 15000);
                    Log("ADB devices -l:");
                    Log(String.IsNullOrEmpty(devices) ? "(нет вывода)" : devices);
                    adbDevice = Regex.IsMatch(devices, @"(?m)^\S+\s+device(\s|$)");
                    if (devices.Contains("unauthorized")) Log("ADB обнаружил телефон, но требуется разрешить USB-отладку на экране.");
                    else if (devices.Contains("offline")) Log("ADB видит устройство в состоянии offline; проверьте кабель и переподключение.");
                    else if (!adbDevice) Log("Авторизованное ADB-устройство не обнаружено.");
                }
                catch (Exception ex) { Log("Ошибка ADB: " + ex.Message); }

                if (adbDevice)
                {
                    ReadAdbProperty(adb, "ro.bootmode");
                    ReadAdbProperty(adb, "sys.boot_completed");
                    ReadAdbProperty(adb, "ro.build.version.release");
                }
            }

            if (fastboot == null)
            {
                Log("Fastboot: fastboot.exe не найден.");
            }
            else
            {
                try
                {
                    string devices = RunProcess(fastboot, "devices", 10000);
                    Log("Fastboot devices: " + (String.IsNullOrEmpty(devices) ? "устройство не обнаружено" : devices));
                    fastbootDevice = !String.IsNullOrEmpty(devices);
                    if (fastbootDevice)
                    {
                        ReadFastbootVariable(fastboot, "product");
                        ReadFastbootVariable(fastboot, "current-slot");
                    }
                }
                catch (Exception ex) { Log("Ошибка Fastboot: " + ex.Message); }
            }

            Log("=== Предварительный вывод ===");
            if (adbDevice)
                Log("Телефон отвечает по ADB. Свойства выше помогут понять, загружена ли Recovery или Android.");
            else if (fastbootDevice)
                Log("Телефон обнаружен в Fastboot. Диагностика не меняла состояние загрузчика.");
            else
                Log("Телефон не обнаружен через ADB/Fastboot. Это не доказывает поломку памяти или прошивки: возможны драйвер, кабель или отсутствие USB-отладки.");

            Log("Если после Reboot телефон снова попадает в Recovery: снимите чехол, проверьте, не зажаты ли кнопки громкости/питания, и запишите точный текст на экране.");
            Log("Если сброс данных уже не помог, не запускайте повторные сбросы и не прошивайте случайные файлы. Нужна проверка точной модели/версии прошивки и, возможно, сервисная диагностика.");
            status.Text = "Статус: диагностика завершена (без изменений телефона)";
            status.ForeColor = Color.DarkBlue;
        }

        private void ReadAdbProperty(string adb, string property)
        {
            try
            {
                string value = RunProcess(adb, "shell getprop " + property, 8000);
                Log("ADB getprop " + property + ": " + (String.IsNullOrEmpty(value) ? "(пусто или недоступно)" : value));
            }
            catch (Exception ex) { Log("Не удалось прочитать " + property + ": " + ex.Message); }
        }

        private void ReadFastbootVariable(string fastboot, string variable)
        {
            try
            {
                string value = RunProcess(fastboot, "getvar " + variable, 8000);
                Log("Fastboot getvar " + variable + ": " + (String.IsNullOrEmpty(value) ? "(не поддерживается или нет ответа)" : value));
            }
            catch (Exception ex) { Log("Не удалось прочитать Fastboot " + variable + ": " + ex.Message); }
        }

        private void ExitRecovery()
        {
            string path = FindTool("adb.exe");
            if (path == null)
            {
                MessageBox.Show("Не найден adb.exe. Для выхода из Recovery через ПК нужен ADB.", "ADB не найден", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string state = RunProcess(path, "get-state", 10000).Trim();
                if (!state.Equals("device", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        "Телефон не предоставляет ADB-доступ в текущем Recovery. Это нормально для некоторых штатных Recovery.\n\n" +
                        "На телефоне выберите Reboot / Перезагрузка, затем Reboot to system / Перезагрузить в систему. " +
                        "Не выбирайте Wipe data.",
                        "ADB в Recovery недоступен", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Log("Выход из Recovery через ADB невозможен: устройство не авторизовано/не предоставляет ADB shell.");
                    return;
                }

                DialogResult confirm = MessageBox.Show(
                    "Отправить adb reboot, чтобы перезагрузить телефон из Recovery в обычную систему? Данные не стираются.",
                    "Выход из Recovery", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;

                Log("Отправляю adb reboot из Recovery...");
                Log(RunProcess(path, "reboot", 15000));
                Log("Команда перезагрузки отправлена.");
            }
            catch (Exception ex) { Log("Не удалось выйти из Recovery: " + ex.Message); }
        }

        private void ExitFastboot()
        {
            string path = FindTool("fastboot.exe");
            if (path == null)
            {
                MessageBox.Show("Не найден fastboot.exe. Поместите его рядом с программой или в platform-tools.", "Fastboot не найден", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string devices = RunProcess(path, "devices", 10000).Trim();
                if (String.IsNullOrEmpty(devices))
                {
                    MessageBox.Show("Fastboot не обнаружил телефон. Проверьте USB-кабель и драйвер Fastboot.", "Устройство не найдено", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Log("Выход из Fastboot отменён: fastboot devices не обнаружил устройство.");
                    return;
                }

                DialogResult confirm = MessageBox.Show(
                    "Перезагрузить телефон из Fastboot в обычную систему командой fastboot reboot? Данные не стираются.",
                    "Выход из Fastboot", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;

                Log("Выполняю: fastboot reboot");
                string result = RunProcess(path, "reboot", 20000);
                Log(String.IsNullOrEmpty(result) ? "Fastboot принял команду перезагрузки." : result);
            }
            catch (Exception ex) { Log("Не удалось выйти из Fastboot: " + ex.Message); }
        }

        private void RunAdb(string command)
        {
            if (adbPath == null) adbPath = FindTool("adb.exe");
            if (adbPath == null)
            {
                MessageBox.Show("Не найден adb.exe. Поместите его рядом с программой или в platform-tools.", "ADB не найден", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string check = RunProcess(adbPath, "get-state", 10000);
                if (!check.Trim().Equals("device", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Телефон не авторизован или не подключён через ADB. Сначала нажмите «Проверить подключение».", "Нет подключения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string actionText = command == "reboot bootloader"
                    ? "ПЕРЕХОД В FASTBOOT"
                    : command == "reboot recovery"
                        ? "ПЕРЕХОД В RECOVERY"
                        : "ПЕРЕЗАГРУЗКА ANDROID";
                DialogResult confirm = MessageBox.Show(
                    "Подтвердите действие: " + actionText + "\\n\\n" +
                    "Будет отправлена команда: adb " + command + "\\n" +
                    "Телефон перезагрузится. Данные не стираются.\\n\\nПродолжить?",
                    "Требуется подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirm != DialogResult.Yes) return;
                Log("Выполняю: adb " + command);
                Log(RunProcess(adbPath, command, 15000));
                Log("Команда отправлена. Если телефон не реагирует, проверьте кабель и драйвер.");
            }
            catch (Exception ex) { Log("Ошибка: " + ex.Message); }
        }
    }
}
