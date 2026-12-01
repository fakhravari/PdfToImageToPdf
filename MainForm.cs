namespace PdfToImageToPdf;

public sealed class MainForm : Form
{
    private readonly TextBox pathBox = new() { Dock = DockStyle.Fill, RightToLeft = RightToLeft.No };
    private readonly Button fileButton = new() { Text = "انتخاب فایل PDF", AutoSize = true };
    private readonly Button folderButton = new() { Text = "انتخاب پوشه", AutoSize = true };
    private readonly Button startButton = new() { Text = "شروع تبدیل", AutoSize = true };
    private readonly TextBox logBox = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, RightToLeft = RightToLeft.No };
    private readonly ProgressBar progressBar = new() { Dock = DockStyle.Fill };
    private bool isProcessing;

    public MainForm()
    {
        Text = "تبدیل PDF به PDF تصویری";
        Size = new Size(800, 520);
        MinimumSize = new Size(600, 400);
        StartPosition = FormStartPosition.CenterScreen;
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([fileButton, folderButton, startButton]);
        layout.Controls.Add(new Label { Text = "مسیر فایل PDF یا پوشه:", AutoSize = true }, 0, 0);
        layout.Controls.Add(pathBox, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        layout.Controls.Add(logBox, 0, 3);
        var footer = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        footer.Controls.Add(new Label { Text = "هشدار: فایل‌های اصلی جایگزین می‌شوند؛ نسخه پشتیبان تهیه کنید. زیرپوشه‌ها نیز پردازش می‌شوند.", AutoSize = true, ForeColor = Color.DarkRed, Dock = DockStyle.Fill }, 0, 0);
        footer.Controls.Add(progressBar, 0, 1);
        layout.Controls.Add(footer, 0, 4);
        Controls.Add(layout);

        fileButton.Click += (_, _) => SelectFile();
        folderButton.Click += (_, _) => SelectFolder();
        startButton.Click += async (_, _) => await StartConversionAsync();
        FormClosing += (_, args) => { if (isProcessing) args.Cancel = true; };
    }

    private void SelectFile()
    {
        using var dialog = new OpenFileDialog { Filter = "PDF files (*.pdf)|*.pdf", CheckFileExists = true };
        if (dialog.ShowDialog(this) == DialogResult.OK) pathBox.Text = dialog.FileName;
    }

    private void SelectFolder()
    {
        using var dialog = new FolderBrowserDialog();
        if (dialog.ShowDialog(this) == DialogResult.OK) pathBox.Text = dialog.SelectedPath;
    }

    private async Task StartConversionAsync()
    {
        string path = pathBox.Text.Trim().Trim('"');
        bool isFolder = Directory.Exists(path);
        if (!isFolder && (!File.Exists(path) || !string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "یک فایل PDF یا پوشه معتبر انتخاب کنید.", "مسیر نامعتبر", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (MessageBox.Show(this, "فایل‌های PDF اصلی جایگزین می‌شوند و پوشه‌ها به همراه زیرپوشه‌ها پردازش خواهند شد. ادامه می‌دهید؟", "تأیید تبدیل", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        isProcessing = true;
        fileButton.Enabled = folderButton.Enabled = startButton.Enabled = pathBox.Enabled = false;
        logBox.Clear();
        progressBar.Value = 0;
        try
        {
            var progress = new Progress<(int current, int total, string message)>(update =>
            {
                progressBar.Maximum = Math.Max(1, update.total);
                progressBar.Value = Math.Min(update.current, progressBar.Maximum);
                logBox.AppendText(update.message + Environment.NewLine);
            });
            await Task.Run(() => Convert(path, isFolder, progress));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            isProcessing = false;
            fileButton.Enabled = folderButton.Enabled = startButton.Enabled = pathBox.Enabled = true;
        }
    }

    private static void Convert(string path, bool isFolder, IProgress<(int current, int total, string message)> progress)
    {
        new Aspose.Pdf.License().SetLicense(Path.Combine(AppContext.BaseDirectory, "Aspose.Total.NET.lic"));
        string[] files = isFolder
            ? Directory.EnumerateFiles(path, "*.pdf", SearchOption.AllDirectories).OrderBy(file => file, StringComparer.OrdinalIgnoreCase).ToArray()
            : [path];
        if (files.Length == 0)
        {
            progress.Report((0, 0, "هیچ فایل PDF پیدا نشد."));
            return;
        }
        var converter = new PdfBatchConverter();
        int failed = 0;
        for (int index = 0; index < files.Length; index++)
        {
            string file = files[index];
            progress.Report((index, files.Length, $"[{index + 1}/{files.Length}] {file}"));
            try
            {
                converter.ProcessAndReplacePdf(file);
                progress.Report((index + 1, files.Length, "  موفق"));
            }
            catch (Exception ex)
            {
                failed++;
                progress.Report((index + 1, files.Length, $"  خطا: {ex.Message}"));
            }
        }
        progress.Report((files.Length, files.Length, $"پایان: {files.Length - failed} موفق، {failed} ناموفق"));
    }
}
