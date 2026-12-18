using CppLanguageEditor.Controls;
using CppLanguageEditor.Models;
using CppLanguageEditor.Parsing;
using System.Diagnostics;

namespace CppLanguageEditor;

public sealed class MainForm : Form
{
    private readonly CppEditor _editor = new();
    private readonly FloatConstantParser _parser = new();
    private readonly AntlrFloatConstantParser _antlrParser = new();
    private readonly ToolStripComboBox _parserMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = 190 };
    private readonly DataGridView _errorsGrid = new();
    private readonly ToolStripStatusLabel _status = new("Готово");
    private readonly ToolStripStatusLabel _cursorStatus = new("Строка: 1, столбец: 1");
    private readonly ToolStrip _toolStrip = new();
    private readonly string[] _textTopics =
    {
        "Постановка задачи", "Грамматика", "Классификация грамматики",
        "Метод анализа", "Тестовый пример", "Список литературы", "Исходный код программы"
    };
    private string? _currentFile;
    private bool _isDirty;
    private bool _loading;
    private bool _isRunningAnalyzer;
    private string _lastObservedText = string.Empty;
    private readonly System.Windows.Forms.Timer _analysisTimer = new() { Interval = 400 };

    public MainForm()
    {
        Text = "C++ Language Editor";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(850, 550);
        Size = new Size(1200, 780);
        KeyPreview = true;
        AllowDrop = true;

        var menu = BuildMenu();
        var split = BuildWorkspace();
        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_status);
        statusStrip.Items.Add(new ToolStripStatusLabel { Spring = true });
        statusStrip.Items.Add(_cursorStatus);

        BuildToolbar();
        _analysisTimer.Tick += (_, _) =>
        {
            _analysisTimer.Stop();
            RunAnalyzer();
        };
        Controls.Add(split);
        Controls.Add(_toolStrip);
        Controls.Add(menu);
        Controls.Add(statusStrip);
        MainMenuStrip = menu;

        _lastObservedText = _editor.EditorText;
        _editor.TextChanged += (_, _) =>
        {

            string currentText = _editor.EditorText;
            bool contentChanged = !string.Equals(currentText, _lastObservedText, StringComparison.Ordinal);
            if (!_loading && contentChanged)
            {
                _lastObservedText = currentText;
                _isDirty = true;
                ClearErrors();
                _analysisTimer.Stop();
                _analysisTimer.Start();
            }
            UpdateTitle();
            UpdateCursorStatus();
        };
        _editor.KeyUp += (_, _) => UpdateCursorStatus();
        _editor.MouseUp += (_, _) => UpdateCursorStatus();
        _errorsGrid.CellDoubleClick += (_, e) => NavigateToError(e.RowIndex);
        FormClosing += OnFormClosing;
        FormClosed += (_, _) => _analysisTimer.Dispose();
        DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true
            ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
                OpenFile(paths[0]);
        };
        KeyDown += HandleShortcuts;
        UpdateTitle();
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("Файл");
        file.DropDownItems.Add(Item("Создать", NewFile, Keys.Control | Keys.N));
        file.DropDownItems.Add(Item("Открыть", OpenDialog, Keys.Control | Keys.O));
        file.DropDownItems.Add(Item("Сохранить", SaveFile, Keys.Control | Keys.S));
        file.DropDownItems.Add(Item("Сохранить как", SaveAs));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(Item("Выход", Close));

        var edit = new ToolStripMenuItem("Правка");
        edit.DropDownItems.Add(Item("Отменить", () => _editor.Undo(), Keys.Control | Keys.Z));
        edit.DropDownItems.Add(Item("Повторить", () => _editor.Redo(), Keys.Control | Keys.Y));
        edit.DropDownItems.Add(new ToolStripSeparator());
        edit.DropDownItems.Add(Item("Вырезать", () => _editor.Cut(), Keys.Control | Keys.X));
        edit.DropDownItems.Add(Item("Копировать", () => _editor.Copy(), Keys.Control | Keys.C));
        edit.DropDownItems.Add(Item("Вставить", () => _editor.Paste(), Keys.Control | Keys.V));
        edit.DropDownItems.Add(Item("Удалить", () => _editor.DeleteSelection(), Keys.Delete));
        edit.DropDownItems.Add(Item("Выделить все", () => _editor.SelectAllText(), Keys.Control | Keys.A));

        var text = new ToolStripMenuItem("Текст");
        foreach (string topic in _textTopics)
            text.DropDownItems.Add(Item(topic, () => ShowTopic(topic)));

        var run = new ToolStripMenuItem("Пуск");
        run.ShortcutKeys = Keys.F5;
        run.Click += (_, _) => RunAnalyzer();

        var help = new ToolStripMenuItem("Справка");
        help.DropDownItems.Add(Item("Вызов справки", ShowHelp, Keys.F1));
        help.DropDownItems.Add(Item("О программе", ShowAbout));

        menu.Items.AddRange(new ToolStripItem[] { file, edit, text, run, help });
        return menu;
    }

    private static ToolStripMenuItem Item(string title, Action action, Keys shortcut = Keys.None)
    {
        var item = new ToolStripMenuItem(title);
        if (shortcut != Keys.None) item.ShortcutKeys = shortcut;
        item.Click += (_, _) => action();
        return item;
    }

    private void BuildToolbar()
    {
        _toolStrip.Dock = DockStyle.Top;
        _toolStrip.GripStyle = ToolStripGripStyle.Hidden;
        _toolStrip.Items.Add(ToolButton("Создать", "Новый документ", NewFile));
        _toolStrip.Items.Add(ToolButton("Открыть", "Открыть файл", OpenDialog));
        _toolStrip.Items.Add(ToolButton("Сохранить", "Сохранить", SaveFile));
        _toolStrip.Items.Add(new ToolStripSeparator());
        _toolStrip.Items.Add(ToolButton("Отменить", "Отменить", () => _editor.Undo()));
        _toolStrip.Items.Add(ToolButton("Повторить", "Повторить", () => _editor.Redo()));
        _toolStrip.Items.Add(new ToolStripSeparator());
        _toolStrip.Items.Add(ToolButton("Копировать", "Копировать", () => _editor.Copy()));
        _toolStrip.Items.Add(ToolButton("Вырезать", "Вырезать", () => _editor.Cut()));
        _toolStrip.Items.Add(ToolButton("Вставить", "Вставить", () => _editor.Paste()));
        _toolStrip.Items.Add(new ToolStripSeparator());
        _toolStrip.Items.Add(new ToolStripLabel("Режим:"));
        _parserMode.Items.AddRange(new object[] { "Рекурсивный спуск", "ANTLR" });
        _parserMode.SelectedIndex = 0;
        _parserMode.ToolTipText = "Выбор синтаксического анализатора";
        _parserMode.SelectedIndexChanged += (_, _) =>
        {
            _status.Text = $"Выбран режим: {_parserMode.SelectedItem}";
            _analysisTimer.Stop();
            _analysisTimer.Start();
        };
        _toolStrip.Items.Add(_parserMode);
        _toolStrip.Items.Add(ToolButton("Пуск", "Проверить объявления вещественных констант выбранным парсером", RunAnalyzer));
        _toolStrip.Items.Add(ToolButton("Справка", "Справка", ShowHelp));
        _toolStrip.Items.Add(ToolButton("О программе", "О программе", ShowAbout));
    }

    private static ToolStripButton ToolButton(string text, string tip, Action action)
    {
        var button = new ToolStripButton(text) { ToolTipText = tip, DisplayStyle = ToolStripItemDisplayStyle.Text };
        button.Click += (_, _) => action();
        return button;
    }

    private Control BuildWorkspace()
    {
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 7,
            SplitterDistance = 490,
            Panel1MinSize = 150,
            Panel2MinSize = 120
        };

        var editorPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        editorPanel.Controls.Add(_editor);
        var editorHeader = new Label
        {
            Text = "Редактор исходного кода C++",
            Dock = DockStyle.Top,
            Height = 25,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(65, 72, 85)
        };
        editorPanel.Controls.Add(editorHeader);
        _editor.Dock = DockStyle.Fill;
        split.Panel1.Controls.Add(editorPanel);

        var resultPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        var resultHeader = new Label
        {
            Text = "Результаты работы языкового процессора",
            Dock = DockStyle.Top,
            Height = 25,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(65, 72, 85)
        };
        ConfigureErrorGrid();
 
        resultPanel.Controls.Add(_errorsGrid);
        resultPanel.Controls.Add(resultHeader);
        resultHeader.BringToFront();
        split.Panel2.Controls.Add(resultPanel);
        return split;
    }

    private void ConfigureErrorGrid()
    {
        _errorsGrid.Dock = DockStyle.Fill;
        _errorsGrid.ReadOnly = true;
        _errorsGrid.AllowUserToAddRows = false;
        _errorsGrid.AllowUserToDeleteRows = false;
        _errorsGrid.MultiSelect = false;
        _errorsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _errorsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _errorsGrid.RowHeadersVisible = false;
        _errorsGrid.Visible = true;
        _errorsGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        _errorsGrid.RowTemplate.Height = 25;
        _errorsGrid.BackgroundColor = Color.White;
        _errorsGrid.Columns.Add("Severity", "Тип");
        _errorsGrid.Columns.Add("Line", "Строка");
        _errorsGrid.Columns.Add("Column", "Столбец");
        _errorsGrid.Columns.Add("Message", "Сообщение");
        _errorsGrid.Columns["Severity"]!.FillWeight = 15;
        _errorsGrid.Columns["Line"]!.FillWeight = 12;
        _errorsGrid.Columns["Column"]!.FillWeight = 12;
        _errorsGrid.Columns["Message"]!.FillWeight = 61;
    }

    public void AddError(EditorError error)
    {
        int row = _errorsGrid.Rows.Add(error.Severity, error.Line, error.Column, error.Message);
        _errorsGrid.Rows[row].Tag = error;
        _errorsGrid.Rows[row].Visible = true;
    }

    public void ClearErrors()
    {
        _errorsGrid.Rows.Clear();
        _editor.ClearErrorHighlights();
    }

    public void HighlightError(int line, int column, int length = 1) =>
        _editor.HighlightError(line, column, length);

    private void NavigateToError(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _errorsGrid.Rows.Count) return;
        if (_errorsGrid.Rows[rowIndex].Tag is not EditorError error) return;
        _editor.GoToPosition(error.Line, error.Column, error.Length);
        _editor.HighlightErrorLine(error.Line);
        _status.Text = $"Переход к ошибке: строка {error.Line}, столбец {error.Column}";
    }

    private void RunAnalyzer()
    {
        if (_isRunningAnalyzer) return;
        _isRunningAnalyzer = true;
        _analysisTimer.Stop();
        try
        {
            string source = _editor.EditorText;
            _lastObservedText = source;
            ClearErrors();

            IReadOnlyList<EditorError> errors = _parserMode.SelectedIndex == 1
                ? _antlrParser.Parse(source)
                : _parser.Parse(source);
            foreach (EditorError error in errors)
            {
                AddError(error);
                _editor.HighlightErrorLine(error.Line);
            }

            string modeName = _parserMode.SelectedIndex == 1 ? "ANTLR" : "рекурсивный спуск";
            _status.Text = errors.Count == 0
                ? $"Проверка ({modeName}) завершена: ошибок не найдено."
                : $"Проверка ({modeName}) завершена: найдено ошибок — {errors.Count}.";
        }
        finally
        {
            _isRunningAnalyzer = false;
        }
    }

    private void NewFile()
    {
        if (!ConfirmDiscardChanges()) return;
        _loading = true;
        _editor.EditorText = string.Empty;
        _lastObservedText = _editor.EditorText;
        _loading = false;
        _currentFile = null;
        _isDirty = false;
        ClearErrors();
        _status.Text = "Создан новый документ";
        UpdateTitle();
    }

    private void OpenDialog()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Исходные файлы C++ (*.cpp;*.h;*.hpp;*.cc)|*.cpp;*.h;*.hpp;*.cc|Текстовые файлы (*.txt)|*.txt|Все файлы (*.*)|*.*",
            Title = "Открыть документ"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) OpenFile(dialog.FileName);
    }

    private void OpenFile(string path)
    {
        if (!ConfirmDiscardChanges()) return;
        try
        {
            _loading = true;
            _editor.EditorText = File.ReadAllText(path);
            _lastObservedText = _editor.EditorText;
            _loading = false;
            _currentFile = path;
            _isDirty = false;
            ClearErrors();
            _status.Text = $"Открыт файл: {Path.GetFileName(path)}";
            UpdateTitle();
        }
        catch (Exception ex)
        {
            _loading = false;
            MessageBox.Show(this, $"Не удалось открыть файл:\n{ex.Message}", "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SaveFile()
    {
        if (string.IsNullOrWhiteSpace(_currentFile)) { SaveAs(); return; }
        SaveTo(_currentFile);
    }

    private void SaveAs()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "Исходный файл C++ (*.cpp)|*.cpp|Заголовочный файл (*.h)|*.h|Текстовый файл (*.txt)|*.txt|Все файлы (*.*)|*.*",
            DefaultExt = "cpp",
            AddExtension = true,
            Title = "Сохранить документ как"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _currentFile = dialog.FileName;
            SaveTo(_currentFile);
        }
    }

    private void SaveTo(string path)
    {
        try
        {
            File.WriteAllText(path, _editor.EditorText);
            _isDirty = false;
            _status.Text = $"Сохранено: {Path.GetFileName(path)}";
            UpdateTitle();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Не удалось сохранить файл:\n{ex.Message}", "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private bool ConfirmDiscardChanges()
    {
        if (!_isDirty) return true;
        var result = MessageBox.Show(this, "Сохранить изменения в текущем документе?",
            "Несохранённые изменения", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (result == DialogResult.Cancel) return false;
        if (result == DialogResult.Yes)
        {
            SaveFile();
            return !_isDirty;
        }
        return true;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!ConfirmDiscardChanges()) e.Cancel = true;
    }

    private void UpdateTitle()
    {
        string name = string.IsNullOrWhiteSpace(_currentFile) ? "Безымянный" : Path.GetFileName(_currentFile);
        Text = $"{name}{(_isDirty ? " *" : "")} — C++ Language Editor";
    }

    private void UpdateCursorStatus()
    {
        int pos = _editor.SelectionStart;
        string source = _editor.EditorText;
        int line = 1, column = 1;
        for (int i = 0; i < Math.Min(pos, source.Length); i++)
        {
            if (source[i] == '\n') { line++; column = 1; }
            else if (source[i] != '\r') column++;
        }
        _cursorStatus.Text = $"Строка: {line}, столбец: {column}";
    }

    private void HandleShortcuts(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5) { RunAnalyzer(); e.Handled = true; }
        else if (e.KeyCode == Keys.F1) { ShowHelp(); e.Handled = true; }
    }

    private void ShowTopic(string topic)
    {
        const string testCode = "// Корректные объявления\n" +
            "const float pi = 3.14f;\n" +
            "constexpr double x = -1.2e-5;\n" +
            "const double fraction = .125;\n" +
            "const long double limit = 12.0L;\n\n" +
            "// Ошибочные объявления — парсер должен их обнаружить\n" +
            "const float missingExponentDigits = 1.2e;\n" +
            "const double missingFraction = 1..2;\n" +
            "const double missingValue = ;\n" +
            "const double integerOnly = 42;\n";

        if (topic == "Тестовый пример")
        {
            _loading = true;
            try
            {
                _editor.EditorText = testCode;
                _lastObservedText = _editor.EditorText;
                _currentFile = null;
                _isDirty = true;
                ClearErrors();
                _analysisTimer.Stop();
                _analysisTimer.Start();
                UpdateTitle();
                _editor.Focus();
                _editor.SelectionStart = 0;
                _editor.SelectionLength = 0;
            }
            finally { _loading = false; }
            return;
        }

        if (topic == "Исходный код программы")
        {
            OpenExternal("https://github.com/TrusovTimofey/CppLanguageEditor");
            return;
        }

        if (topic == "Список литературы")
        {
            ShowTextWindow(topic,
                "Список литературы и материалов\r\n\r\n" +
                "1. Материалы проекта и исходные документы: папка Google Drive:\r\n" + "https://drive.google.com/drive/folders/1MniXSO3hFpuJ7efA96PdaYLkl8PzAvSb"
                );
            return;
        }

        string content = topic switch
        {
            "Постановка задачи" =>
                "Разработать синтаксический анализатор объявлений вещественных констант языка C/C++ " +
                "на основе заданной контекстно-свободной грамматики. Анализатор должен находить " +
                "некорректные объявления и передавать сведения об ошибках в графический интерфейс.",
            "Грамматика" => GrammarText(),
            "Классификация грамматики" => ClassificationText(),
            "Метод анализа" =>
                "Для реализации синтаксического анализатора данной грамматики можно использовать " +
                "метод рекурсивного спуска. В программе отдельные методы анализатора разбирают " +
                "соответствующие нетерминалы грамматики: объявление, спецификатор, тип, список " +
                "констант, идентификатор и вещественный литерал.",
            _ => "Для этого раздела нет текста в исходном документе."
        };
        ShowTextWindow(topic, content);
    }

    private static string GrammarText() => """
        Контекстно-свободная грамматика G для синтаксического анализа объявлений вещественных констант языка C++.

        <Program> → <WSOpt> <Declaration> <ProgramTail> <WSOpt>
        <ProgramTail> → <WSOpt> <Declaration> <ProgramTail> | ε
        <Declaration> → <Specifier> <WS> <Type> <WS> <ConstList> <WSOpt> ;
        <Specifier> → const | constexpr
        <Type> → float | double | long <WS> double
        <ConstList> → <Const> <ConstListTail>
        <ConstListTail> → <WSOpt> , <WSOpt> <Const> <ConstListTail> | ε
        <Const> → <ID> <WSOpt> = <WSOpt> <Value>
        <Value> → + <FLOAT_LITERAL> | - <FLOAT_LITERAL> | <FLOAT_LITERAL>
        <FLOAT_LITERAL> → <Digits> . <DigitsOpt> <ExponentOpt> <SuffixOpt>
                       | . <Digits> <ExponentOpt> <SuffixOpt>
                       | <Digits> <Exponent> <SuffixOpt>
        <Exponent> → e <SignOpt> <Digits> | E <SignOpt> <Digits>
        <SignOpt> → ε | + | -
        <SuffixOpt> → ε | f | F | l | L
        <Digits> → <Digit> <DigitsTail>
        <Digit> → 0 | 1 | … | 9
        <ID> → <IDStart> <IDTail>
        <IDStart> → <Letter> | _
        <IDChar> → <Letter> | <Digit> | _
        <Letter> → a…z | A…Z
        <WS> → один или более пробельных символов
        <WSOpt> → ε | <WS>

        Терминальный алфавит: латинские буквы, цифры, _, ., +, -, =, запятая, точка с запятой,
        пробел, табуляция, перевод строки и возврат каретки.

        FLOAT_LITERAL задаёт десятичный вещественный литерал с точкой и/или экспонентой,
        с необязательным суффиксом f/F или l/L. Шестнадцатеричные литералы и разделители цифр
        грамматикой не предусмотрены.
        """;

    private static string ClassificationText() => """
        Грамматика G = (Vₙ, Vₜ, P, Z).

        Vₙ — множество нетерминальных символов грамматики, включающее Program, Declaration,
        Specifier, Type, ConstList, Const, Value, FLOAT_LITERAL и вспомогательные символы.

        Vₜ — множество терминальных символов: a…z, A…Z, 0…9, _, ., +, -, =, запятая,
        точка с запятой, пробел, табуляция, перевод строки и возврат каретки.

        P — множество продукций, приведённых в разделе «Грамматика».
        Z — начальный символ грамматики: Program.

        По классификации Хомского грамматика относится к типу 2 (контекстно-свободным),
        поскольку в левой части каждой продукции находится ровно один нетерминальный символ.
        В данной записи грамматика не является регулярной (тип 3): в правой части некоторых
        правил присутствует несколько нетерминалов. Она также не относится к типу 1 в данной
        записи, поскольку содержит ε-продукции для нетерминалов, отличных от начального символа.
        """;

    private void ShowTextWindow(string title, string content,
        (string Text, string Url)[]? links = null)
    {
        var window = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(780, 620),
            MinimumSize = new Size(560, 400),
            ShowInTaskbar = false
        };
        var textBox = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            DetectUrls = true,
            Font = new Font("Consolas", 10F),
            Text = content,
            BorderStyle = BorderStyle.FixedSingle
        };
        window.Controls.Add(textBox);
        if (links is { Length: > 0 })
        {
            var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(8) };
            foreach (var link in links)
            {
                var label = new LinkLabel { Text = link.Text, AutoSize = true, Margin = new Padding(8) };
                label.LinkClicked += (_, _) => OpenExternal(link.Url);
                panel.Controls.Add(label);
            }
            window.Controls.Add(panel);
        }
        window.ShowDialog(this);
    }

    private static void OpenExternal(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось открыть ссылку: {ex.Message}", "Открытие ссылки",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowHelp()
    {
        string help = """
        C++ Language Editor — краткая справка

        Файл:
        • Создать (Ctrl+N) — новый документ.
        • Открыть (Ctrl+O) — открыть текстовый файл.
        • Сохранить (Ctrl+S) — сохранить документ.
        • Сохранить как — сохранить под новым именем.
        • Выход — закрыть приложение с проверкой несохранённых изменений.

        Правка:
        • Отменить (Ctrl+Z), Повторить (Ctrl+Y).
        • Вырезать (Ctrl+X), Копировать (Ctrl+C), Вставить (Ctrl+V).
        • Удалить — удалить выделенный фрагмент.
        • Выделить все (Ctrl+A).

        Текст:
        • Постановка задачи, грамматика, классификация и метод анализа — справочные материалы.
        • Тестовый пример — загружает демонстрационный код и запускает автоматическую проверку.
        • Список литературы — содержит ссылки на материалы проекта и репозиторий.
        • Исходный код программы — открывает репозиторий GitHub.

        Пуск (F5):
        Запускает синтаксический анализ объявлений вещественных констант выбранным режимом.
        В панели инструментов можно выбрать рекурсивный спуск или ANTLR.

        Редактор:
        Подсветка базовых конструкций C++ и нумерация строк.
        Двойной щелчок по ошибке в таблице переводит курсор к её позиции.
        """;
        MessageBox.Show(this, help, "Вызов справки", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowAbout()
    {
        MessageBox.Show(this,
            "C++ Language Editor\nВерсия 1.0\n\nТекстовый редактор — основа будущего языкового процессора.",
            "О программе", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
