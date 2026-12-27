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
        private readonly TextBox connectionOutput = new TextBox();
        private bool connectionCheckActive;
        private readonly Label status = new Label();
        private string adbPath;
        private string fastbootPath;
        private readonly ProgressBar installProgress = new ProgressBar();
        private readonly Label installStatus = new Label();
        private Button installButton;
        private Button stopButton;
        private BackgroundWorker installWorker;
        private const string PlatformToolsUrl = "https://dl.google.com/android/repository/platform-tools_r34.0.4-windows.zip";

        private readonly TabControl contentPanel = new TabControl();
        private readonly Button[] navButtons = new Button[4];
        private TabPage overviewTab, connectionTab, diagnosticsTab, toolsTab;

        public MainForm()
        {
            Text = "Realme Recovery Tool";
            MinimumSize = new Size(900, 600);
            Size = new Size(1120, 760);
            WindowState = FormWindowState.Maximized;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(17, 15, 31);
            Font = new Font("Segoe UI", 9F);
            ForeColor = Color.FromArgb(238, 235, 250);

            Panel sidebar = new Panel();
            sidebar.BackColor = Color.FromArgb(25, 21, 43);
            sidebar.SetBounds(0, 0, 205, 820);
            sidebar.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(sidebar);

            Label brandMark = new Label();
            brandMark.Text = "R";
            brandMark.Font = new Font("Segoe UI", 22F, FontStyle.Bold);
            brandMark.ForeColor = Color.White;
            brandMark.BackColor = Color.FromArgb(116, 79, 220);
            brandMark.TextAlign = ContentAlignment.MiddleCenter;
            brandMark.SetBounds(22, 24, 46, 46);
            sidebar.Controls.Add(brandMark);

            Label brand = new Label();
            brand.Text = "REALME";
            brand.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            brand.ForeColor = Color.White;
            brand.SetBounds(80, 25, 110, 22);
            sidebar.Controls.Add(brand);

            Label brandSub = new Label();
            brandSub.Text = "RECOVERY TOOL";
            brandSub.Font = new Font("Segoe UI", 7.5F, FontStyle.Bold);
            brandSub.ForeColor = Color.FromArgb(160, 148, 190);
            brandSub.SetBounds(81, 48, 112, 18);
            sidebar.Controls.Add(brandSub);

            Label navCaption = new Label();
            navCaption.Text = "РАБОЧЕЕ ПРОСТРАНСТВО";
            navCaption.Font = new Font("Segoe UI", 7F, FontStyle.Bold);
            navCaption.ForeColor = Color.FromArgb(125, 115, 157);
            navCaption.SetBounds(20, 112, 175, 20);
            sidebar.Controls.Add(navCaption);

            AddNavItem(sidebar, "▣   Обзор", 20, true);
            AddNavItem(sidebar, "⌁   Подключение", 66, false);
            AddNavItem(sidebar, "⚙   Диагностика", 112, false);
            AddNavItem(sidebar, "↓   Инструменты", 158, false);

            Button destroyButton = new Button();
            destroyButton.Text = "✖   Уничтожить программу";
            destroyButton.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            destroyButton.ForeColor = Color.FromArgb(255, 220, 220);
            destroyButton.BackColor = Color.FromArgb(105, 38, 55);
            destroyButton.TextAlign = ContentAlignment.MiddleLeft;
            destroyButton.Padding = new Padding(12, 0, 0, 0);
            destroyButton.SetBounds(12, 624, 181, 38);
            destroyButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            destroyButton.FlatStyle = FlatStyle.Flat;
            destroyButton.FlatAppearance.BorderSize = 0;
            destroyButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(145, 45, 65);
            destroyButton.Cursor = Cursors.Hand;
            destroyButton.Click += delegate { DestroyProgram(); };
            sidebar.Controls.Add(destroyButton);

            Panel sidebarBottom = new Panel();
            sidebarBottom.BackColor = Color.FromArgb(36, 30, 59);
            sidebarBottom.SetBounds(14, 700, 177, 72);
            sidebarBottom.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            sidebar.Controls.Add(sidebarBottom);

            Label version = new Label();
            version.Text = "DESKTOP EDITION";
            version.Font = new Font("Segoe UI", 7F, FontStyle.Bold);
            version.ForeColor = Color.FromArgb(157, 145, 190);
            version.SetBounds(12, 12, 150, 17);
            sidebarBottom.Controls.Add(version);

            Label safe = new Label();
            safe.Text = "●  Безопасный режим";
            safe.Font = new Font("Segoe UI", 8F);
            safe.ForeColor = Color.FromArgb(117, 207, 166);
            safe.SetBounds(12, 34, 155, 20);
            sidebarBottom.Controls.Add(safe);

            contentPanel.SetBounds(205, 0, 900, 820);
            contentPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            contentPanel.Font = new Font("Segoe UI", 9F);
            contentPanel.Padding = new Point(12, 12);
            contentPanel.Appearance = TabAppearance.Normal;
            contentPanel.ItemSize = new Size(150, 34);
            contentPanel.SizeMode = TabSizeMode.Fixed;
            contentPanel.DrawMode = TabDrawMode.OwnerDrawFixed;
            contentPanel.DrawItem += DrawTab;
            contentPanel.SelectedIndexChanged += delegate { UpdateNavSelection(); };
            Controls.Add(contentPanel);

            overviewTab = CreateTab("Обзор");
            connectionTab = CreateTab("Подключение");
            diagnosticsTab = CreateTab("Диагностика");
            toolsTab = CreateTab("Инструменты");

            Label pageTitle = new Label();
            pageTitle.Text = "Панель управления";
            pageTitle.Font = new Font("Segoe UI", 21F, FontStyle.Bold);
            pageTitle.ForeColor = Color.White;
            pageTitle.SetBounds(22, 18, 550, 40);
            overviewTab.Controls.Add(pageTitle);

            Label pageSub = new Label();
            pageSub.Text = "Основные действия и состояние телефона";
            pageSub.Font = new Font("Segoe UI", 9F);
            pageSub.ForeColor = Color.FromArgb(155, 148, 179);
            pageSub.SetBounds(25, 59, 650, 22);
            overviewTab.Controls.Add(pageSub);

            Panel statusCard = CreateCard();
            statusCard.SetBounds(22, 100, 830, 82);
            statusCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            overviewTab.Controls.Add(statusCard);

            Label statusCaption = new Label();
            statusCaption.Text = "СОСТОЯНИЕ УСТРОЙСТВА";
            statusCaption.Font = new Font("Segoe UI", 7.5F, FontStyle.Bold);
            statusCaption.ForeColor = Color.FromArgb(157, 146, 190);
            statusCaption.SetBounds(18, 12, 250, 18);
            statusCard.Controls.Add(statusCaption);

            status.Text = "Ожидание проверки подключения";
            status.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            status.ForeColor = Color.FromArgb(226, 220, 244);
            status.SetBounds(18, 35, 780, 28);
            statusCard.Controls.Add(status);

            Label actionsTitle = CreateSectionTitle("БЫСТРЫЕ ДЕЙСТВИЯ");
            actionsTitle.SetBounds(24, 205, 400, 22);
            overviewTab.Controls.Add(actionsTitle);

            AddButton(overviewTab, "Перезагрузить Android", 22, 240, 260, 48, delegate { RunAdb("reboot"); });
            AddButton(overviewTab, "Открыть Recovery", 294, 240, 260, 48, delegate { RunAdb("reboot recovery"); });
            AddButton(overviewTab, "Открыть Fastboot", 566, 240, 286, 48, delegate { RunAdb("reboot bootloader"); });
            AddButton(overviewTab, "Выйти из Recovery", 22, 300, 400, 48, delegate { ExitRecovery(); });
            AddButton(overviewTab, "Выйти из Fastboot", 438, 300, 414, 48, delegate { ExitFastboot(); });

            Label connectionTitle = CreateSectionTitle("USB / ADB / FASTBOOT");
            connectionTitle.SetBounds(24, 24, 500, 24);
            connectionTab.Controls.Add(connectionTitle);
            Label connectionInfo = new Label();
            connectionInfo.Text = "Подключите телефон кабелем, включите USB-отладку и подтвердите RSA-запрос на экране телефона.";
            connectionInfo.ForeColor = Color.FromArgb(190, 182, 214);
            connectionInfo.SetBounds(24, 58, 800, 42);
            connectionTab.Controls.Add(connectionInfo);
            AddButton(connectionTab, "Проверить подключение", 22, 118, 300, 48, delegate { CheckConnection(); });
            Panel connectionCard = CreateCard();
            connectionCard.SetBounds(22, 190, 830, 420);
            connectionCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);
            connectionCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            connectionTab.Controls.Add(connectionCard);
            Label connectionNote = new Label();
            connectionNote.Text = "Если устройство не определяется: проверьте кабель, USB-драйвер Realme и режим USB на телефоне. Статус проверки отображается в разделе «Обзор», подробности — в журнале «Диагностика».";
            connectionNote.ForeColor = Color.FromArgb(190, 182, 214);
            connectionNote.SetBounds(16, 12, 790, 42);
            connectionCard.Controls.Add(connectionNote);
            connectionOutput.Multiline = true;
            connectionOutput.ReadOnly = true;
            connectionOutput.WordWrap = true;
            connectionOutput.ScrollBars = ScrollBars.Vertical;
            connectionOutput.BorderStyle = BorderStyle.None;
            connectionOutput.Font = new Font("Consolas", 9F);
            connectionOutput.ForeColor = Color.FromArgb(211, 205, 230);
            connectionOutput.BackColor = Color.FromArgb(29, 25, 47);
            connectionOutput.SetBounds(14, 62, 800, 340);
            connectionOutput.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            connectionCard.Controls.Add(connectionOutput);
            connectionOutput.Text = "Нажмите «Проверить подключение». Результаты появятся здесь.";

            Label diagTitle = CreateSectionTitle("ПРОВЕРКИ УСТРОЙСТВА");
            diagTitle.SetBounds(24, 24, 500, 24);
            diagnosticsTab.Controls.Add(diagTitle);
            AddButton(diagnosticsTab, "Диагностика Recovery Loop", 22, 64, 400, 46, delegate { DiagnoseRecoveryLoop(); });
            AddButton(diagnosticsTab, "Проверка залипания кнопок", 438, 64, 414, 46, delegate { DiagnoseStuckButtons(); });
            Label logTitle = CreateSectionTitle("ЖУРНАЛ СОБЫТИЙ");
            logTitle.SetBounds(24, 132, 400, 22);
            diagnosticsTab.Controls.Add(logTitle);
            Panel logCard = CreateCard();
            logCard.SetBounds(22, 162, 830, 420);
            logCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            diagnosticsTab.Controls.Add(logCard);

            log.Multiline = true;
            log.ReadOnly = true;
            log.ScrollBars = ScrollBars.Vertical;
            log.WordWrap = true;
            log.BorderStyle = BorderStyle.None;
            log.Font = new Font("Consolas", 9F);
            log.ForeColor = Color.FromArgb(211, 205, 230);
            log.BackColor = Color.FromArgb(29, 25, 47);
            log.SetBounds(14, 12, 800, 390);
            log.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            logCard.Controls.Add(log);

            Label toolsTitle = CreateSectionTitle("ADB / FASTBOOT — КОМПОНЕНТЫ");
            toolsTitle.SetBounds(24, 24, 500, 24);
            toolsTab.Controls.Add(toolsTitle);
            Panel toolsCard = CreateCard();
            toolsCard.SetBounds(22, 64, 830, 150);
            toolsCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            toolsTab.Controls.Add(toolsCard);

            installStatus.Text = "Подготовка Platform-Tools...";
            installStatus.ForeColor = Color.FromArgb(220, 214, 239);
            installStatus.SetBounds(16, 12, 790, 20);
            toolsCard.Controls.Add(installStatus);

            installProgress.SetBounds(16, 44, 795, 14);
            installProgress.Minimum = 0;
            installProgress.Maximum = 100;
            installProgress.Value = 0;
            installProgress.BackColor = Color.FromArgb(48, 41, 69);
            toolsCard.Controls.Add(installProgress);

            installButton = new Button();
            installButton.Text = "Установить / продолжить";
            installButton.SetBounds(16, 78, 195, 38);
            StyleButton(installButton, true);
            installButton.Click += delegate { StartPlatformToolsInstall(); };
            toolsCard.Controls.Add(installButton);

            stopButton = new Button();
            stopButton.Text = "Остановить загрузку";
            stopButton.SetBounds(222, 78, 180, 38);
            StyleButton(stopButton, false);
            stopButton.Enabled = false;
            stopButton.Click += delegate { StopPlatformToolsInstall(); };
            toolsCard.Controls.Add(stopButton);

            Label note = new Label();
            note.Text = "Загрузка ADB и Fastboot с официального сервера Google. Диагностика не прошивает телефон и не стирает данные.";
            note.ForeColor = Color.FromArgb(150, 143, 174);
            note.SetBounds(414, 78, 395, 45);
            toolsCard.Controls.Add(note);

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
                installStatus.Text = "Компоненты не установлены. Нажмите кнопку, чтобы запросить разрешение на загрузку.";
            }
            Log("Подключите телефон USB-кабелем, разблокируйте его и подтвердите запрос «Разрешить USB-отладку».");
        }

        private void DestroyProgram()
        {
            string toolsDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RealmeRecoveryTool");

            DialogResult choice = MessageBox.Show(
                "Как выполнить удаление?\n\n" +
                "ДА — удалить программу, а также ADB, Fastboot и загруженный архив Platform-Tools.\n\n" +
                "НЕТ — удалить только Realme Recovery Tool. ADB/Fastboot останутся на компьютере.\n\n" +
                "ОТМЕНА — ничего не удалять.",
                "Уничтожить программу",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button3);

            if (choice == DialogResult.Cancel) return;
            bool removeTools = choice == DialogResult.Yes;

            string appDirectory = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string exePath = Application.ExecutablePath;
            string uninstaller = Path.Combine(appDirectory, "unins000.exe");
            bool installedVersion = File.Exists(uninstaller);

            string scriptPath = Path.Combine(Path.GetTempPath(),
                "RealmeRecoveryTool_remove_" + Guid.NewGuid().ToString("N") + ".cmd");

            StringBuilder script = new StringBuilder();
            script.AppendLine("@echo off");
            script.AppendLine("ping 127.0.0.1 -n 3 >nul");

            if (installedVersion)
            {
                script.AppendLine("if exist " + QuoteBatch(uninstaller) +
                    " start /wait \"\" " + QuoteBatch(uninstaller) +
                    " /VERYSILENT /SUPPRESSMSGBOXES /NORESTART");
                script.AppendLine("ping 127.0.0.1 -n 3 >nul");
                script.AppendLine("if exist " + QuoteBatch(appDirectory) +
                    " rmdir /s /q " + QuoteBatch(appDirectory));
            }
            else
            {
                script.AppendLine("del /f /q " + QuoteBatch(exePath));
            }

            if (removeTools)
            {
                script.AppendLine("if exist " + QuoteBatch(toolsDirectory) +
                    " rmdir /s /q " + QuoteBatch(toolsDirectory));
            }

            script.AppendLine("del /f /q \"%~f0\"");
            try
            {
                File.WriteAllText(scriptPath, script.ToString(), Encoding.Default);
                ProcessStartInfo start = new ProcessStartInfo();
                start.FileName = "cmd.exe";
                start.Arguments = "/c \"" + scriptPath + "\"";
                start.CreateNoWindow = true;
                start.UseShellExecute = true;
                if (installedVersion) start.Verb = "runas";
                Process.Start(start);

                MessageBox.Show(
                    removeTools
                        ? "Удаление запущено. Программа закроется; будут удалены также ADB, Fastboot и архив Platform-Tools."
                        : "Удаление программы запущено. ADB и Fastboot останутся в папке LocalAppData.",
                    "Удаление запущено",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                Application.Exit();
            }
            catch (Win32Exception ex)
            {
                try { if (File.Exists(scriptPath)) File.Delete(scriptPath); } catch { }
                MessageBox.Show(
                    "Не удалось запустить удаление. Возможно, запрос прав администратора был отклонён.\n\n" + ex.Message,
                    "Ошибка удаления",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                try { if (File.Exists(scriptPath)) File.Delete(scriptPath); } catch { }
                MessageBox.Show("Не удалось запустить удаление:\n" + ex.Message,
                    "Ошибка удаления", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private string QuoteBatch(string value)
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private Panel CreateCard()
        {
            Panel panel = new Panel();
            panel.BackColor = Color.FromArgb(29, 25, 47);
            return panel;
        }

        private Label CreateSectionTitle(string caption)
        {
            Label label = new Label();
            label.Text = caption;
            label.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            label.ForeColor = Color.FromArgb(165, 153, 202);
            return label;
        }

        private TabPage CreateTab(string title)
        {
            TabPage page = new TabPage(title);
            page.BackColor = Color.FromArgb(17, 15, 31);
            page.ForeColor = Color.FromArgb(238, 235, 250);
            contentPanel.TabPages.Add(page);
            return page;
        }

        private void AddNavItem(Panel parent, string caption, int y, bool selected)
        {
            Button item = new Button();
            item.Text = caption;
            item.Font = new Font("Segoe UI", 9F, selected ? FontStyle.Bold : FontStyle.Regular);
            item.TextAlign = ContentAlignment.MiddleLeft;
            item.Padding = new Padding(12, 0, 0, 0);
            item.SetBounds(12, 154 + y, 181, 38);
            item.FlatStyle = FlatStyle.Flat;
            item.FlatAppearance.BorderSize = 0;
            item.Cursor = Cursors.Hand;

            int index = caption.IndexOf("Подключение", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 :
                        caption.IndexOf("Диагностика", StringComparison.OrdinalIgnoreCase) >= 0 ? 2 :
                        caption.IndexOf("Инструменты", StringComparison.OrdinalIgnoreCase) >= 0 ? 3 : 0;
            navButtons[index] = item;
            item.Click += delegate
            {
                contentPanel.SelectedIndex = index;
                UpdateNavSelection();
            };
            parent.Controls.Add(item);
            UpdateNavSelection();
        }

        private void UpdateNavSelection()
        {
            for (int i = 0; i < navButtons.Length; i++)
            {
                Button item = navButtons[i];
                if (item == null) continue;
                bool selected = contentPanel.SelectedIndex == i;
                item.BackColor = selected ? Color.FromArgb(83, 58, 145) : Color.FromArgb(25, 21, 43);
                item.ForeColor = selected ? Color.White : Color.FromArgb(169, 160, 192);
                item.Font = new Font("Segoe UI", 9F, selected ? FontStyle.Bold : FontStyle.Regular);
                item.FlatAppearance.MouseOverBackColor = Color.FromArgb(58, 47, 91);
            }
        }

        private void DrawTab(object sender, DrawItemEventArgs e)
        {
            bool selected = e.Index == contentPanel.SelectedIndex;
            Color back = selected ? Color.FromArgb(83, 58, 145) : Color.FromArgb(29, 25, 47);
            Color fore = selected ? Color.White : Color.FromArgb(180, 171, 205);
            using (SolidBrush brush = new SolidBrush(back))
                e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, contentPanel.TabPages[e.Index].Text,
                new Font("Segoe UI", 9F, selected ? FontStyle.Bold : FontStyle.Regular),
                e.Bounds, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (selected)
            {
                using (Pen pen = new Pen(Color.FromArgb(157, 125, 245), 2F))
                    e.Graphics.DrawLine(pen, e.Bounds.Left + 8, e.Bounds.Bottom - 2, e.Bounds.Right - 8, e.Bounds.Bottom - 2);
            }
        }

        private void StyleButton(Button button, bool primary)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = primary ? Color.FromArgb(132, 99, 225) : Color.FromArgb(75, 65, 103);
            button.BackColor = primary ? Color.FromArgb(105, 72, 196) : Color.FromArgb(42, 36, 65);
            button.ForeColor = Color.White;
            button.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
        }

        private void AddButton(Control parent, string caption, int x, int y, int w, int h, Action action)
        {
            Button b = new Button();
            b.Text = caption;
            b.SetBounds(x, y, w, h);
            StyleButton(b, caption == "Проверить подключение" || caption == "Открыть Recovery");
            parent.Controls.Add(b);
            b.Click += delegate { action(); };
        }

        private void Log(string value)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + value + Environment.NewLine;
            log.AppendText(line);
            if (connectionCheckActive) connectionOutput.AppendText(line);
        }

        private string GetToolsDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RealmeRecoveryTool",
                "platform-tools-win7");
        }

        private string GetPartialZipPath()
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RealmeRecoveryTool");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "platform-tools-r34.0.4-windows.zip.part");
        }

        private void StartPlatformToolsInstall()
        {
            if (installWorker != null && installWorker.IsBusy) return;

            DialogResult permission = MessageBox.Show(
                "Разрешить загрузку и распаковку Android Platform-Tools 34.0.4 (ADB и Fastboot) с официального сервера Google?\\n\\n" +
                "Файлы будут сохранены только в папке LocalAppData\\RealmeRecoveryTool.\\n" +
                "Системные файлы Windows и данные телефона не изменяются.\\n\\nПродолжить?",
                "Разрешение на установку компонентов",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (permission != DialogResult.Yes)
            {
                installStatus.Text = "Установка отменена: разрешение не выдано.";
                Log("Пользователь отказал в установке Platform-Tools. Никаких файлов не скачивали.");
                return;
            }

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

            HttpWebResponse downloadResponse = null;
            try
            {
                downloadResponse = (HttpWebResponse)request.GetResponse();
            }
            catch (WebException ex)
            {
                HttpWebResponse errorResponse = ex.Response as HttpWebResponse;
                if (existing > 0 && errorResponse != null &&
                    errorResponse.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
                {
                    errorResponse.Close();
                    try { File.Delete(partialZip); } catch { }
                    existing = 0;

                    worker.ReportProgress(0, "Сервер отклонил продолжение загрузки (416). Начинаю загрузку заново...");
                    request = (HttpWebRequest)WebRequest.Create(PlatformToolsUrl);
                    request.UserAgent = "RealmeRecoveryTool";
                    request.AllowAutoRedirect = true;
                    downloadResponse = (HttpWebResponse)request.GetResponse();
                }
                else
                {
                    throw;
                }
            }

            using (HttpWebResponse response = downloadResponse)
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
            Directory.CreateDirectory(toolsDir);

            using (FileStream stream = File.OpenRead(partialZip))
            using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                string root = Path.GetFullPath(toolsDir) + Path.DirectorySeparatorChar;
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

                    string destination = Path.GetFullPath(Path.Combine(toolsDir, relative));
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
                Path.Combine(GetToolsDirectory(), name),
                Path.Combine(baseDir, name),
                Path.Combine(baseDir, "platform-tools-win7", name)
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
            connectionCheckActive = true;
            connectionOutput.Clear();
            connectionOutput.AppendText("Начинаю проверку подключения..." + Environment.NewLine);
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
            connectionOutput.AppendText(Environment.NewLine + (adbReady ? "ИТОГ: телефон доступен через ADB." : "ИТОГ: авторизованное ADB-подключение не найдено.") + Environment.NewLine);
            connectionCheckActive = false;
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
                    adbReady = Regex.IsMatch(devices, @"(?m)^\S+\s+device(\s|$)");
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
