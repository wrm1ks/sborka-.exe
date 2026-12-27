using System;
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

        public MainForm()
        {
            Text = "Realme Recovery Tool — проверка подключения";
            MinimumSize = new Size(700, 560);
            Size = new Size(780, 650);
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

            Label note = new Label();
            note.Text = "Диагностика только читает состояние подключения и свойства системы — ничего не прошивает и не стирает.";
            note.SetBounds(22, 258, 690, 30);
            Controls.Add(note);

            log.Multiline = true;
            log.ReadOnly = true;
            log.ScrollBars = ScrollBars.Vertical;
            log.Font = new Font("Consolas", 9F);
            log.BackColor = Color.White;
            log.SetBounds(20, 295, 710, 300);
            log.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(log);

            Log("Проверяю Android Platform-Tools...");
            EnsurePlatformTools();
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

        private void EnsurePlatformTools()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string toolsDir = Path.Combine(baseDir, "platform-tools");
            string adb = Path.Combine(toolsDir, "adb.exe");
            string fastboot = Path.Combine(toolsDir, "fastboot.exe");

            if (File.Exists(adb) && File.Exists(fastboot))
            {
                Log("ADB и Fastboot уже установлены.");
                return;
            }

            string zipPath = Path.Combine(Path.GetTempPath(), "realme-platform-tools.zip");
            const string downloadUrl = "https://dl.google.com/android/repository/platform-tools-latest-windows.zip";

            try
            {
                Log("Скачиваю официальные Android Platform-Tools с серверов Google...");
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                using (WebClient client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "RealmeRecoveryTool");
                    client.DownloadFile(downloadUrl, zipPath);
                }

                Log("Распаковываю ADB и Fastboot...");
                Directory.CreateDirectory(baseDir);
                using (FileStream stream = File.OpenRead(zipPath))
                using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    string root = Path.GetFullPath(baseDir);
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                        if (!relative.StartsWith("platform-tools" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            continue;

                        string destination = Path.GetFullPath(Path.Combine(baseDir, relative));
                        if (!destination.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Недопустимый путь внутри архива.");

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

                if (!File.Exists(adb) || !File.Exists(fastboot))
                    throw new FileNotFoundException("В загруженном архиве не найдены adb.exe и fastboot.exe.");

                Log("Android Platform-Tools успешно установлены в папку platform-tools.");
            }
            catch (Exception ex)
            {
                Log("Не удалось автоматически установить Platform-Tools: " + ex.Message);
                Log("Проверьте интернет и повторно запустите программу.");
            }
            finally
            {
                try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { }
            }
        }

        private string FindTool(string name)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = {
                Path.Combine(baseDir, name),
                Path.Combine(baseDir, "platform-tools", name)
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
                DialogResult confirm = MessageBox.Show("Отправить телефону команду: adb " + command + " ?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;
                Log("Выполняю: adb " + command);
                Log(RunProcess(adbPath, command, 15000));
                Log("Команда отправлена. Если телефон не реагирует, проверьте кабель и драйвер.");
            }
            catch (Exception ex) { Log("Ошибка: " + ex.Message); }
        }
    }
}
