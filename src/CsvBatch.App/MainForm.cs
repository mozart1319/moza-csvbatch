using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CsvBatch.Core;

namespace CsvBatch.App
{
    internal sealed class LoadedFile
    {
        public string Name = "";
        public string Text = "";
    }

    internal sealed class MainForm : Form
    {
        private readonly AppSettings _settings;
        private readonly List<LoadedFile> _files = new();
        private bool _licensed;
        private string _buyer = "";
        private CsvResult? _lastResult;
        private bool _suppressRecompute;

        private ListView _fileList = null!;
        private ComboBox _inputDelimiter = null!;
        private ComboBox _mergeMode = null!;
        private ComboBox _dedupeMode = null!;
        private CheckedListBox _dedupeColumns = null!;
        private CheckBox _trimBox = null!;
        private CheckBox _removeEmptyBox = null!;
        private NumericUpDown _splitSize = null!;
        private ComboBox _outputDelimiter = null!;
        private TextBox _outputFolder = null!;
        private DataGridView _preview = null!;
        private Label _stats = null!;
        private Label _status = null!;
        private Label _licenseStatus = null!;
        private Button _processButton = null!;

        public MainForm()
        {
            _settings = AppSettings.Load();
            Text = Program.AppName + " " + Program.Version;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(880, 600);
            var wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(
                Math.Min(1180, Math.Max(880, wa.Width - 24)),
                Math.Min(800, Math.Max(600, wa.Height - 24)));
            Font = new Font("Segoe UI", 9f);
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 172));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 216));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildFilesGroup(), 0, 1);
            root.Controls.Add(BuildOptionsGroup(), 0, 2);
            root.Controls.Add(BuildPreviewGroup(), 0, 3);
            root.Controls.Add(BuildBottomPanel(), 0, 4);

            ApplySettings();
            UpdateLicenseStatus();
            Recompute();
            FormClosing += (_, _) => SaveSettingsFromControls();
        }

        // ---------- header ----------
        private Control BuildHeader()
        {
            var panel = new Panel { Dock = DockStyle.Fill, Height = 58 };
            var title = new Label { Text = "Moza CSVBatch", Font = new Font("Segoe UI", 16f, FontStyle.Bold), AutoSize = true, Location = new Point(2, 0) };
            var sub = new Label
            {
                Text = "Merge, split and clean CSV files by header — offline. No account, no uploads, originals untouched.",
                AutoSize = true, Location = new Point(4, 32), ForeColor = Color.FromArgb(70, 80, 95)
            };
            panel.Controls.Add(title);
            panel.Controls.Add(sub);

            var right = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            _licenseStatus = new Label { AutoSize = true, Margin = new Padding(0, 8, 10, 0) };
            var licenseBtn = new Button { Text = "License…", AutoSize = true, Margin = new Padding(0, 4, 6, 0) };
            licenseBtn.Click += (_, _) => ShowActivateDialog();
            var aboutBtn = new Button { Text = "About", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
            aboutBtn.Click += (_, _) => ShowAboutDialog();
            right.Controls.Add(_licenseStatus);
            right.Controls.Add(licenseBtn);
            right.Controls.Add(aboutBtn);
            panel.Controls.Add(right);
            return panel;
        }

        // ---------- files ----------
        private Control BuildFilesGroup()
        {
            var group = new GroupBox { Text = "1 · CSV files", Dock = DockStyle.Fill };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(6, 4, 6, 0) };
            var add = new Button { Text = "Add CSV files…", AutoSize = true };
            add.Click += (_, _) => AddFilesDialog();
            var samples = new Button { Text = "Load samples", AutoSize = true };
            samples.Click += (_, _) => LoadSamples();
            var remove = new Button { Text = "Remove selected", AutoSize = true };
            remove.Click += (_, _) => RemoveSelected();
            var clear = new Button { Text = "Clear", AutoSize = true };
            clear.Click += (_, _) => { _files.Clear(); Recompute(); };
            bar.Controls.Add(add); bar.Controls.Add(samples); bar.Controls.Add(remove); bar.Controls.Add(clear);

            _fileList = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.FixedSingle
            };
            _fileList.Columns.Add("#", 36);
            _fileList.Columns.Add("File", 320);
            _fileList.Columns.Add("Columns", 80);
            _fileList.Columns.Add("Data rows", 90);
            _fileList.Columns.Add("Notes", 420);
            _fileList.AllowDrop = true;
            _fileList.DragEnter += OnDragEnter;
            _fileList.DragDrop += OnDragDrop;
            _fileList.SelectedIndexChanged += (_, _) => { };
            group.Controls.Add(_fileList);
            group.Controls.Add(bar);
            return group;
        }

        // ---------- options ----------
        private static Label OptLabel(string text) => new Label { Text = text, AutoSize = true, Margin = new Padding(0, 5, 0, 0) };

        private Control BuildOptionsGroup()
        {
            var group = new GroupBox { Text = "2 · Merge and clean", Dock = DockStyle.Fill };
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 3, Padding = new Padding(8) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            group.Controls.Add(table);

            _inputDelimiter = DelimCombo();
            _mergeMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            _mergeMode.Items.Add(new ComboItem("Union of all headers", "union"));
            _mergeMode.Items.Add(new ComboItem("First file headers only", "first"));
            _mergeMode.SelectedIndex = 0;

            _dedupeMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            _dedupeMode.Items.Add(new ComboItem("None", "none"));
            _dedupeMode.Items.Add(new ComboItem("Whole identical rows", "row"));
            _dedupeMode.Items.Add(new ComboItem("Selected columns only", "columns"));
            _dedupeMode.SelectedIndex = 0;

            _splitSize = new NumericUpDown { Width = 90, Minimum = 0, Maximum = 10000000, Value = 0 };
            _outputDelimiter = DelimCombo(false);

            table.Controls.Add(OptLabel("Input delimiter"), 0, 0); table.Controls.Add(WidthTo(_inputDelimiter, 160), 1, 0);
            table.Controls.Add(OptLabel("Merge columns"), 2, 0); table.Controls.Add(_mergeMode, 3, 0);
            table.Controls.Add(OptLabel("Split every N rows"), 4, 0); table.Controls.Add(_splitSize, 5, 0);

            table.Controls.Add(OptLabel("Exact dedupe"), 0, 1); table.Controls.Add(_dedupeMode, 1, 1);
            _trimBox = new CheckBox { Text = "Trim spaces in cells", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 0) };
            _removeEmptyBox = new CheckBox { Text = "Remove empty rows", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 0) };
            var checks = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            checks.Controls.Add(_trimBox); checks.Controls.Add(_removeEmptyBox);
            table.SetColumnSpan(checks, 2);
            table.Controls.Add(checks, 2, 1);
            table.Controls.Add(OptLabel("Output delimiter"), 4, 1); table.Controls.Add(WidthTo(_outputDelimiter, 160), 5, 1);

            var dedupeLabel = OptLabel("Dedupe columns");
            _dedupeColumns = new CheckedListBox { Height = 62, Enabled = false, BorderStyle = BorderStyle.FixedSingle };
            _dedupeColumns.ItemCheck += (_, _) => BeginInvoke((Action)Recompute);
            table.Controls.Add(dedupeLabel, 0, 2);
            table.Controls.Add(_dedupeColumns, 1, 2);
            table.SetColumnSpan(_dedupeColumns, 2);

            var outPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            _outputFolder = new TextBox { Width = 300 };
            var browse = new Button { Text = "Browse…", AutoSize = true };
            browse.Click += (_, _) =>
            {
                using var dlg = new FolderBrowserDialog { Description = "Choose where output CSV files are saved. Original files are never modified." };
                if (!string.IsNullOrWhiteSpace(_outputFolder.Text)) dlg.SelectedPath = _outputFolder.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK) _outputFolder.Text = dlg.SelectedPath;
            };
            var outLabel = new Label { Text = "Save outputs to", AutoSize = true, Margin = new Padding(10, 5, 6, 0) };
            outPanel.Controls.Add(outLabel); outPanel.Controls.Add(_outputFolder); outPanel.Controls.Add(browse);
            table.Controls.Add(outPanel, 3, 2);
            table.SetColumnSpan(outPanel, 3);

            foreach (var c in new ComboBox[] { _inputDelimiter, _mergeMode, _dedupeMode, _outputDelimiter })
                c.SelectedIndexChanged += (_, _) => { if (!_suppressRecompute) Recompute(); };
            foreach (var c in new Control[] { _trimBox, _removeEmptyBox })
                c.Click += (_, _) => { if (!_suppressRecompute) Recompute(); };
            _splitSize.ValueChanged += (_, _) => { if (!_suppressRecompute) Recompute(); };

            var hint = new Label
            {
                Text = "Exact dedupe only — no fuzzy matching. Text such as 00123 is kept exactly as text. UTF-8, UTF-8 BOM and Windows-1252 inputs are decoded automatically.",
                AutoSize = true, ForeColor = Color.FromArgb(70, 80, 95), Margin = new Padding(8, 2, 0, 0)
            };
            group.Controls.Add(new Panel { Height = 22, Dock = DockStyle.Bottom, Controls = { hint } });
            return group;
        }

        private static Control WidthTo(Control c, int w) { c.Width = w; return c; }

        private sealed class ComboItem
        {
            public string Text; public string Value;
            public ComboItem(string t, string v) { Text = t; Value = v; }
            public override string ToString() => Text;
        }

        private static ComboBox DelimCombo(bool withAuto = true)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            if (withAuto) c.Items.Add(new ComboItem("Detect automatically", "auto"));
            c.Items.Add(new ComboItem("Comma (,)", ","));
            c.Items.Add(new ComboItem("Semicolon (;)", ";"));
            c.Items.Add(new ComboItem("Tab", "\\t"));
            c.Items.Add(new ComboItem("Pipe (|)", "|"));
            c.SelectedIndex = 0;
            return c;
        }

        private static string ComboValue(ComboBox c)
        {
            return (c.SelectedItem as ComboItem)?.Value ?? "auto";
        }

        private static void SetComboValue(ComboBox c, string value)
        {
            for (int i = 0; i < c.Items.Count; i++)
                if ((c.Items[i] as ComboItem)?.Value == value) { c.SelectedIndex = i; return; }
        }

        // ---------- preview / bottom ----------
        private Control BuildPreviewGroup()
        {
            var group = new GroupBox { Text = "3 · Preview (first 50 output rows)", Dock = DockStyle.Fill };
            _stats = new Label { Dock = DockStyle.Top, Height = 20, Text = "Add files to see row counts and a preview.", ForeColor = Color.FromArgb(50, 60, 75), Padding = new Padding(6, 2, 0, 0) };
            group.Controls.Add(_stats);
            _preview = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
                BackgroundColor = Color.White, BorderStyle = BorderStyle.FixedSingle
            };
            group.Controls.Add(_preview);
            return group;
        }

        private Control BuildBottomPanel()
        {
            var panel = new Panel { Dock = DockStyle.Fill, Height = 52 };
            _status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(50, 60, 75) };
            panel.Controls.Add(_status);
            _processButton = new Button
            {
                Text = "Process and save outputs", Dock = DockStyle.Right, Width = 240, Height = 42,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold), Enabled = false
            };
            _processButton.Click += (_, _) => ProcessOutputs();
            panel.Controls.Add(_processButton);
            return panel;
        }

        // ---------- state / compute ----------
        private CsvOptions CurrentOptions()
        {
            var checkedCols = new List<string>();
            foreach (var item in _dedupeColumns.CheckedItems) checkedCols.Add(item.ToString() ?? "");
            string outDelim = ComboValue(_outputDelimiter);
            return new CsvOptions
            {
                MergeMode = ComboValue(_mergeMode),
                DedupeMode = ComboValue(_dedupeMode),
                DedupeColumns = checkedCols,
                Trim = _trimBox.Checked,
                RemoveEmpty = _removeEmptyBox.Checked,
                SplitSize = (int)_splitSize.Value,
                OutputDelimiter = outDelim == "\\t" ? '\t' : outDelim[0],
                InputDelimiter = ComboValue(_inputDelimiter)
            };
        }

        private List<CsvTable> ParseLoadedFiles()
        {
            string inDelim = ComboValue(_inputDelimiter);
            return _files.Select(f => CsvCore.TableFromText(f.Name, f.Text, inDelim)).ToList();
        }

        private void Recompute()
        {
            if (_suppressRecompute) return;
            try
            {
                var tables = ParseLoadedFiles();

                // file list
                _fileList.BeginUpdate();
                _fileList.Items.Clear();
                for (int i = 0; i < tables.Count; i++)
                {
                    var t = tables[i];
                    var notes = new List<string>();
                    if (t.TruncatedCells > 0) notes.Add(t.TruncatedCells + " extra cell(s) dropped");
                    if (t.LeadingEmpty > 0) notes.Add(t.LeadingEmpty + " leading empty row(s) skipped");
                    var item = new ListViewItem(new[]
                    {
                        (i + 1).ToString(), t.Name, t.Headers.Count.ToString(), t.Rows.Count.ToString(), string.Join("; ", notes)
                    });
                    item.Tag = t.Name;
                    _fileList.Items.Add(item);
                }
                _fileList.EndUpdate();

                // dedupe column checkboxes, preserving current checks
                var previouslyChecked = new HashSet<string>(_dedupeColumns.CheckedItems.Cast<object>().Select(o => o.ToString() ?? ""));
                var mergedPreview = CsvCore.MergeTables(tables, ComboValue(_mergeMode));
                _dedupeColumns.BeginUpdate();
                _dedupeColumns.Items.Clear();
                foreach (string h in mergedPreview.Headers)
                {
                    int idx = _dedupeColumns.Items.Add(h);
                    if (previouslyChecked.Contains(h)) _dedupeColumns.SetItemChecked(idx, true);
                }
                _dedupeColumns.EndUpdate();
                _dedupeColumns.Enabled = ComboValue(_dedupeMode) == "columns" && mergedPreview.Headers.Count > 0;

                if (tables.Count == 0)
                {
                    _lastResult = null;
                    _preview.DataSource = null; _preview.Columns.Clear();
                    _stats.Text = "Add files to see row counts and a preview.";
                    _status.Text = "No files added yet. Drag CSV files onto this window or use Add CSV files.";
                    _processButton.Enabled = false;
                    return;
                }

                var opts = CurrentOptions();
                var result = CsvCore.BuildOutputs(tables, opts);
                _lastResult = result;

                _stats.Text = result.Headers.Count == 0
                    ? "No columns found in the added file(s)."
                    : $"Columns: {string.Join(", ", result.Headers)}  ·  Output data rows: {result.OutputRows}";

                FillPreview(result.Parts.Count > 0 ? result.Parts[0] : null);

                if (opts.DedupeMode == "columns" && opts.DedupeColumns.Count == 0)
                {
                    _status.Text = "Select at least one dedupe column, or choose a different dedupe mode.";
                    _processButton.Enabled = false;
                }
                else
                {
                    _status.Text = $"{tables.Count} file(s) loaded. Merged {result.MergedRows} rows → {result.OutputRows} rows after cleaning " +
                                   $"({result.RemovedEmpty} empty, {result.RemovedDupes} duplicate removed), in {result.Parts.Count} output file(s).";
                    _processButton.Enabled = result.Headers.Count > 0;
                }
                if (!_licensed && result.OutputRows > LicenseCore.TrialRowLimit && result.Headers.Count > 0)
                {
                    _status.Text += $" Trial limit: {LicenseCore.TrialRowLimit:N0} rows per run — this output has {result.OutputRows:N0} rows. A license (USD {LicenseCore.PriceUsd:0.00} one-time) removes the limit.";
                }
            }
            catch (Exception ex)
            {
                _status.ForeColor = Color.Firebrick;
                _status.Text = "Error: " + ex.Message;
            }
        }

        private void FillPreview(CsvTable? table)
        {
            _preview.DataSource = null;
            _preview.Columns.Clear();
            _preview.Rows.Clear();
            if (table == null || table.Headers.Count == 0) return;
            foreach (string h in table.Headers)
                _preview.Columns.Add(h, h);
            foreach (var r in table.Rows.Take(50))
                _preview.Rows.Add(r.Cast<object>().ToArray());
        }

        // ---------- file handling ----------
        private void AddFilesDialog()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Choose CSV files", Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                Multiselect = true, CheckFileExists = true
            };
            if (dlg.ShowDialog(this) == DialogResult.OK) AddFiles(dlg.FileNames);
        }

        private void AddFiles(IEnumerable<string> paths)
        {
            int added = 0, skipped = 0;
            foreach (string path in paths)
            {
                if (!path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) { skipped++; continue; }
                try
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    _files.Add(new LoadedFile { Name = Path.GetFileName(path), Text = CsvCore.DecodeCsvBytes(bytes) });
                    added++;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"Could not read {Path.GetFileName(path)}:\r\n{ex.Message}", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            if (skipped > 0) _status.Text = $"Skipped {skipped} non-CSV file(s).";
            if (added > 0) Recompute();
        }

        private void LoadSamples()
        {
            _files.Clear();
            _files.Add(new LoadedFile
            {
                Name = "sample-a.csv",
                Text = "id,name,code,qty\r\n00123,\"Widget, large\",A-1, 3 \r\n00123,\"Widget, large\",A-1,3\r\n\r\n00456,Gadget,B-2,5\r\n"
            });
            _files.Add(new LoadedFile
            {
                Name = "sample-b.csv",
                Text = "code,id,extra\r\nA-1,00789,yes\r\nB-2,00456,yes\r\n"
            });
            Recompute();
        }

        private void RemoveSelected()
        {
            var names = new List<string>();
            foreach (ListViewItem item in _fileList.SelectedItems) names.Add(item.Text == "" ? "" : (item.SubItems[1].Text ?? ""));
            if (names.Count == 0)
            {
                // remove by index instead (names may repeat)
                var idxs = _fileList.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
                foreach (int i in idxs) if (i >= 0 && i < _files.Count) _files.RemoveAt(i);
            }
            else
            {
                var idxs = _fileList.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
                foreach (int i in idxs) if (i >= 0 && i < _files.Count) _files.RemoveAt(i);
            }
            Recompute();
        }

        private void OnDragEnter(object? sender, DragEventArgs e)
        {
            e.Effect = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnDragDrop(object? sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetData(DataFormats.FileDrop) is string[] paths) AddFiles(paths);
        }

        // ---------- process ----------
        private void ProcessOutputs()
        {
            Recompute();
            var result = _lastResult;
            var opts = CurrentOptions();
            if (result == null || result.Headers.Count == 0) return;
            if (opts.DedupeMode == "columns" && opts.DedupeColumns.Count == 0)
            {
                MessageBox.Show(this, "Select at least one dedupe column, or choose a different dedupe mode.", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!_licensed && result.OutputRows > LicenseCore.TrialRowLimit)
            {
                var answer = MessageBox.Show(this,
                    $"Trial version limit: {LicenseCore.TrialRowLimit:N0} output rows per run.\r\nThis output has {result.OutputRows:N0} rows.\r\n\r\n" +
                    $"A one-time license (USD {LicenseCore.PriceUsd:0.00}) removes the limit for this and future runs.\r\nSupport: {Program.SupportEmail}\r\n\r\nActivate a license now?",
                    Program.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (answer == DialogResult.Yes) ShowActivateDialog();
                return;
            }

            string folder = _outputFolder.Text.Trim();
            if (string.IsNullOrWhiteSpace(folder))
            {
                folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CSVBatch Output");
                _outputFolder.Text = folder;
            }
            try
            {
                Directory.CreateDirectory(folder);
                var names = CsvCore.OutputFileNames(result.Parts.Count, opts.SplitSize > 0);
                var saved = new List<string>();
                for (int i = 0; i < result.Parts.Count; i++)
                {
                    var part = result.Parts[i];
                    var allRows = new List<List<string>> { part.Headers };
                    allRows.AddRange(part.Rows);
                    string csv = CsvCore.SerializeCsv(allRows, opts.OutputDelimiter);
                    string path = FreePath(folder, names[i]);
                    File.WriteAllText(path, "\uFEFF" + csv, new UTF8Encoding(false));
                    saved.Add(path);
                }
                SaveSettingsFromControls();
                _status.ForeColor = Color.FromArgb(50, 60, 75);
                _status.Text = $"Saved {saved.Count} file(s) to {folder}: {result.OutputRows} data rows " +
                               $"({result.RemovedEmpty} empty and {result.RemovedDupes} duplicate rows removed). Original files were not modified.";
                var open = MessageBox.Show(this, $"Saved {saved.Count} output file(s):\r\n" + string.Join("\r\n", saved.Select(Path.GetFileName)) +
                    $"\r\n\r\n{result.OutputRows} data rows ({result.RemovedEmpty} empty, {result.RemovedDupes} duplicate removed).\r\n\r\nOpen the output folder now?",
                    Program.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (open == DialogResult.Yes)
                    Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Saving outputs failed:\r\n" + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string FreePath(string folder, string fileName)
        {
            string candidate = Path.Combine(folder, fileName);
            if (!File.Exists(candidate)) return candidate;
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);
            for (int n = 1; n < 10000; n++)
            {
                candidate = Path.Combine(folder, $"{stem}-{n}{ext}");
                if (!File.Exists(candidate)) return candidate;
            }
            return candidate;
        }

        // ---------- license / about ----------
        private void UpdateLicenseStatus()
        {
            var check = LicenseCore.VerifyLicense(_settings.LicenseKey, LicenseKey.PublicKeyXml);
            _licensed = check.Valid;
            _buyer = check.Buyer;
            if (_licensed)
            {
                _licenseStatus.Text = "Licensed" + (string.IsNullOrEmpty(_buyer) ? "" : $" to {_buyer}");
                _licenseStatus.ForeColor = Color.ForestGreen;
            }
            else
            {
                _licenseStatus.Text = $"Trial — up to {LicenseCore.TrialRowLimit:N0} rows per run";
                _licenseStatus.ForeColor = Color.FromArgb(160, 90, 0);
            }
        }

        private void ShowActivateDialog()
        {
            using var form = new Form
            {
                Text = "Activate Moza CSVBatch license", Width = 560, Height = 300,
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false
            };
            var info = new Label
            {
                Dock = DockStyle.Top, Height = 76,
                Text = $"A one-time license is USD {LicenseCore.PriceUsd:0.00} (perpetual, no subscription) and removes the {LicenseCore.TrialRowLimit:N0}-row trial limit.\r\n\r\n" +
                       $"After ordering, paste the license key from your email below.\r\nQuestions / ordering: {Program.SupportEmail}",
                Padding = new Padding(12, 10, 12, 0)
            };
            form.Controls.Add(info);
            var keyBox = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9f) };
            if (_licensed) keyBox.Text = _settings.LicenseKey;
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 84, Padding = new Padding(12, 6, 12, 10) };
            var error = new Label { Dock = DockStyle.Top, Height = 34, ForeColor = Color.Firebrick, Text = "" };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 30 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            var activate = new Button { Text = "Activate", AutoSize = true };
            activate.Click += (_, _) =>
            {
                var check = LicenseCore.VerifyLicense(keyBox.Text, LicenseKey.PublicKeyXml);
                if (!check.Valid)
                {
                    error.Text = check.Error;
                    return;
                }
                _settings.LicenseKey = string.Concat(keyBox.Text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
                _settings.Save();
                UpdateLicenseStatus();
                Recompute();
                form.DialogResult = DialogResult.OK;
                form.Close();
            };
            buttons.Controls.Add(cancel); buttons.Controls.Add(activate);
            bottom.Controls.Add(buttons); bottom.Controls.Add(error);
            form.Controls.Add(keyBox); form.Controls.Add(bottom); form.Controls.Add(info);
            form.CancelButton = cancel;
            form.ShowDialog(this);
        }

        private void ShowAboutDialog()
        {
            string licenseLine = _licensed
                ? $"License: perpetual, licensed to {_buyer}."
                : $"License: trial (up to {LicenseCore.TrialRowLimit:N0} output rows per run). One-time perpetual license USD {LicenseCore.PriceUsd:0.00}.";
            MessageBox.Show(this,
                $"{Program.AppName} {Program.Version}\r\nPublisher: Moza Creator\r\n\r\n" +
                "Offline CSV merge, split and clean for Windows:\r\n" +
                "• Merge multiple CSV files by header name (union or first-file columns)\r\n" +
                "• Exact dedupe by whole row or selected columns\r\n" +
                "• Trim spaces, remove empty rows, split every N rows (header repeated)\r\n" +
                "• Input delimiter auto-detection; UTF-8, BOM and Windows-1252 decoding\r\n" +
                "• Preview counts and rows before saving; originals never modified\r\n\r\n" +
                licenseLine + "\r\n" +
                "No account, no uploads, no ads, no subscription. Files stay on this device.\r\n" +
                $"Support: {Program.SupportEmail}",
                $"About {Program.AppName}", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------- settings ----------
        private void ApplySettings()
        {
            _suppressRecompute = true;
            try
            {
                SetComboValue(_inputDelimiter, _settings.InputDelimiter);
                SetComboValue(_mergeMode, _settings.MergeMode);
                SetComboValue(_dedupeMode, _settings.DedupeMode);
                SetComboValue(_outputDelimiter, _settings.OutputDelimiter);
                _trimBox.Checked = _settings.Trim;
                _removeEmptyBox.Checked = _settings.RemoveEmpty;
                _splitSize.Value = _settings.SplitSize < 0 ? 0 : (_settings.SplitSize > 10000000 ? 10000000 : _settings.SplitSize);
                _outputFolder.Text = !string.IsNullOrWhiteSpace(_settings.OutputFolder)
                    ? _settings.OutputFolder
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CSVBatch Output");
            }
            finally { _suppressRecompute = false; }
        }

        private void SaveSettingsFromControls()
        {
            _settings.OutputFolder = _outputFolder.Text.Trim();
            _settings.InputDelimiter = ComboValue(_inputDelimiter);
            _settings.MergeMode = ComboValue(_mergeMode);
            _settings.DedupeMode = ComboValue(_dedupeMode);
            _settings.Trim = _trimBox.Checked;
            _settings.RemoveEmpty = _removeEmptyBox.Checked;
            _settings.SplitSize = (int)_splitSize.Value;
            _settings.OutputDelimiter = ComboValue(_outputDelimiter);
            _settings.Save();
        }
    }
}
