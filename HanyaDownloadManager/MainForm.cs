using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Text.Json;

namespace HanyaDownloadManager;

public sealed class MainForm : Form
{
    private readonly RichTextBox output = new();
    private readonly TextBox command = new();
    private readonly Button send = new();
    private readonly ComboBox themePicker = new();
    private readonly Label status = new();
    private Process? engine;
    private StreamWriter? engineInput;
    private bool dark = true;
    private string engineState = "starting";
    private readonly Dictionary<string, Button> navButtons = new();
    private readonly string root = AppContext.BaseDirectory;
    private readonly string settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Hanya-Download-Manager", "settings.json");

    public MainForm()
    {
        Text = "Hanya-Download Manager";
        MinimumSize = new Size(960, 640);
        Size = new Size(1180, 760);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        BuildUi();
        LoadTheme();
        ApplyTheme();
        SetEngineState("starting");
        Shown += (_, _) => StartEngine();
        FormClosing += (_, _) => StopEngine();
    }

    private void BuildUi()
    {
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 245));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(shell);

        var side = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18) };
        shell.Controls.Add(side, 0, 0);

        var brand = new Label {
            Text = "HANYA\nDOWNLOAD MANAGER",
            Font = new Font("Segoe UI Semibold", 17, FontStyle.Bold),
            AutoSize = false, Height = 76, Dock = DockStyle.Top
        };
        side.Controls.Add(brand);

        var nav = new FlowLayoutPanel {
            Dock = DockStyle.Top, Height = 330, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true, Padding = new Padding(0, 18, 0, 0)
        };
        side.Controls.Add(nav);

        AddNav(nav, "Русский язык", "1", "Выбрать русский язык при первом запуске.", "setup");
        AddNav(nav, "English language", "2", "Choose English during first-run setup.", "setup");
        AddNav(nav, "Войти в Apple Account", "1", "Открыть вход в Apple Account.", "login");
        AddNav(nav, "Режим установки IPA", "2", "Перейти в режим установки локальных IPA.", "login");
        AddNav(nav, "Поиск и покупка", "1", "Поиск приложения и покупка без загрузки.", "downloader");
        AddNav(nav, "Поиск и загрузка", "2", "Поиск приложения и загрузка последней версии.", "downloader");
        AddNav(nav, "Выбрать версию IPA", "3", "Поиск приложения и выбор версии.", "downloader");
        AddNav(nav, "Список: покупка", "4", "Открыть готовые списки приложений для покупки.", "downloader");
        AddNav(nav, "Список: загрузка", "5", "Открыть готовые списки приложений для загрузки.", "downloader");
        AddNav(nav, "Список: версии", "6", "Открыть готовые списки с выбором версии.", "downloader");
        AddNav(nav, "Проверить iOS", "7", "Проверка минимальной версии iOS для IPA.", "downloader");
        AddNav(nav, "Установить на устройство", "8", "Установка IPA из папки Apps.", "downloader");
        AddNav(nav, "Аккаунты Apple", "9", "Добавление, переключение и выход из аккаунтов.", "downloader");
        AddNav(nav, "Проверить iOS", "1", "Проверка минимальной версии iOS для IPA.", "installer");
        AddNav(nav, "Установить IPA", "2", "Установка IPA из папки Apps.", "installer");
        AddNav(nav, "В режим загрузчика", "5", "Вернуться к функциям загрузки.", "installer");


        var settings = new GroupBox { Text = "Внешний вид", Dock = DockStyle.Bottom, Height = 105, Padding = new Padding(12) };
        side.Controls.Add(settings);
        themePicker.DropDownStyle = ComboBoxStyle.DropDownList;
        themePicker.Items.AddRange(new object[] { "Тёмная", "Светлая", "Системная" });
        themePicker.Dock = DockStyle.Top;
        themePicker.SelectedIndexChanged += (_, _) => { ApplyTheme(); SaveTheme(); };
        settings.Controls.Add(themePicker);

        var main = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(20) };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        shell.Controls.Add(main, 1, 0);

        var header = new Panel { Dock = DockStyle.Fill };
        main.Controls.Add(header, 0, 0);
        var title = new Label { Text = "Рабочая область", Font = new Font("Segoe UI Semibold", 20, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) };
        header.Controls.Add(title);
        status.Text = "Подготовка движка…";
        status.AutoSize = true;
        status.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        status.Location = new Point(650, 14);
        header.Controls.Add(status);

        output.Dock = DockStyle.Fill;
        output.ReadOnly = true;
        output.WordWrap = false;
        output.Font = new Font("Cascadia Mono", 9.5f);
        output.BorderStyle = BorderStyle.FixedSingle;
        main.Controls.Add(output, 0, 1);

        var inputPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(0, 10, 0, 0) };
        inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        main.Controls.Add(inputPanel, 0, 2);
        command.Dock = DockStyle.Fill;
        command.PlaceholderText = "Введите ответ на запрос движка…";
        command.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { SendInput(); e.SuppressKeyPress = true; } };
        inputPanel.Controls.Add(command, 0, 0);
        send.Text = "Отправить";
        send.Dock = DockStyle.Fill;
        send.Click += (_, _) => SendInput();
        inputPanel.Controls.Add(send, 1, 0);

        var note = new Label {
            Text = "Подсказка: исходный движок пока работает через текстовые запросы. Ответы вводятся здесь; быстрые действия слева отправляют пункты меню.",
            Dock = DockStyle.Bottom, Height = 54, AutoSize = false
        };
        side.Controls.Add(note);
    }

    private void AddNav(FlowLayoutPanel nav, string label, string value, string tip, string state)
    {
        var key = state + ":" + label;
        var b = new Button { Text = label, Width = 205, Height = 42, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 4, 0, 4), Tag = value, Enabled = false };
        b.Click += async (_, _) => await SendToEngine((string)b.Tag!);
        b.AccessibleDescription = tip;
        navButtons[key] = b;
        nav.Controls.Add(b);
    }

    private void SetEngineState(string state)
    {
        engineState = state;
        foreach (var item in navButtons)
            item.Value.Enabled = item.Key.StartsWith(state + ":", StringComparison.Ordinal);
        status.Text = state switch
        {
            "setup" => "Первоначальная настройка",
            "login" => "Требуется вход",
            "downloader" => "Загрузчик готов",
            "installer" => "Режим установки",
            _ => "Подготовка движка…"
        };
    }

    private void StartEngine()
    {
        var script = Path.Combine(root, "Engine", "IPA_Downloader.ps1");
        var ps = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(script))
        {
            Append("Не найден исходный движок: " + script);
            status.Text = "Движок не найден";
            return;
        }
        try
        {
            var psi = new ProcessStartInfo(ps) {
                Arguments = "-NoLogo -NoProfile -ExecutionPolicy Bypass -File " + Quote(script),
                WorkingDirectory = Path.GetDirectoryName(script)!,
                UseShellExecute = false, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.Environment["HANYA_GUI"] = "1";
            engine = new Process { StartInfo = psi, EnableRaisingEvents = true };
            engine.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                const string marker = "__HANYA_STATE_";
                if (e.Data.StartsWith(marker, StringComparison.Ordinal) && e.Data.EndsWith("__", StringComparison.Ordinal))
                {
                    var state = e.Data.Substring(marker.Length, e.Data.Length - marker.Length - 2).ToLowerInvariant();
                    BeginInvoke(new Action(() => SetEngineState(state)));
                    return;
                }
                Append(e.Data);
            };
            engine.ErrorDataReceived += (_, e) => { if (e.Data != null) Append("[ошибка] " + e.Data); };
            engine.Exited += (_, _) => BeginInvoke(new Action(() => status.Text = "Движок остановлен"));
            engine.Start();
            engineInput = engine.StandardInput;
            engine.BeginOutputReadLine();
            engine.BeginErrorReadLine();
            status.Text = "Движок запущен";
            Append("Hanya-Download Manager запущен. Исходный движок IPA Downloader 4.6.6b.");
            Append("Вводите ответы на запросы движка в поле снизу.");
        }
        catch (Exception ex)
        {
            status.Text = "Не удалось запустить";
            Append("Ошибка запуска PowerShell: " + ex.Message);
        }
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    private async Task SendToEngine(string value)
    {
        await SendInput(value);
    }

    private async Task SendInput(string? explicitValue = null)
    {
        var value = explicitValue ?? command.Text;
        if (string.IsNullOrWhiteSpace(value)) return;
        if (engineInput == null || engine == null || engine.HasExited)
        {
            Append("Движок сейчас не запущен.");
            return;
        }
        try
        {
            await engineInput.WriteLineAsync(value);
            await engineInput.FlushAsync();
            Append("> " + value);
            if (explicitValue == null) command.Clear();
        }
        catch (Exception ex) { Append("Не удалось передать ввод: " + ex.Message); }
    }

    private void Append(string line)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(new Action(() => Append(line))); return; }
        output.AppendText(line + Environment.NewLine);
        output.SelectionStart = output.TextLength;
        output.ScrollToCaret();
    }

    private void StopEngine()
    {
        try { if (engine is { HasExited: false }) engine.Kill(true); } catch { }
        engineInput?.Dispose();
        engine?.Dispose();
    }

    private void LoadTheme()
    {
        try
        {
            if (File.Exists(settingsPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
                var value = doc.RootElement.GetProperty("theme").GetString();
                themePicker.SelectedIndex = value switch { "light" => 1, "system" => 2, _ => 0 };
            }
            else themePicker.SelectedIndex = 0;
        }
        catch { themePicker.SelectedIndex = 0; }
    }

    private void SaveTheme()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
            var value = themePicker.SelectedIndex switch { 1 => "light", 2 => "system", _ => "dark" };
            File.WriteAllText(settingsPath, JsonSerializer.Serialize(new { theme = value }));
        }
        catch { }
    }

    private void ApplyTheme()
    {
        bool useDark = themePicker.SelectedIndex switch
        {
            1 => false,
            2 => IsSystemDark(),
            _ => true
        };
        dark = useDark;
        var back = useDark ? Color.FromArgb(22, 24, 29) : Color.FromArgb(246, 247, 250);
        var panel = useDark ? Color.FromArgb(30, 33, 40) : Color.White;
        var fore = useDark ? Color.FromArgb(232, 235, 241) : Color.FromArgb(30, 34, 42);
        BackColor = back; ForeColor = fore;
        ApplyToControls(this, back, panel, fore);
        output.BackColor = useDark ? Color.FromArgb(15, 17, 21) : Color.White;
        output.ForeColor = fore;
        command.BackColor = panel; command.ForeColor = fore;
        Invalidate(true);
    }

    private static void ApplyToControls(Control parent, Color back, Color panel, Color fore)
    {
        foreach (Control c in parent.Controls)
        {
            c.ForeColor = fore;
            c.BackColor = c is Button ? panel : back;
            if (c is Button b) { b.FlatAppearance.BorderColor = Color.FromArgb(80, 90, 105); }
            ApplyToControls(c, back, panel, fore);
        }
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return Convert.ToInt32(key?.GetValue("AppsUseLightTheme") ?? 0) == 0;
        }
        catch { return true; }
    }
}
