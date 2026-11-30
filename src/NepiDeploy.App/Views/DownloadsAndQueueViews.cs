using System.Diagnostics;
using NepiDeploy.App.Theme;
using NepiDeploy.Core;
using NepiDeploy.Download;
using NepiDeploy.Install;

namespace NepiDeploy.App.Views;

public sealed class DownloadsView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly DoubleBufferedListView _lv = new();
    private readonly Label _lblModeNote = new();

    public DownloadsView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var hdr = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        hdr.Controls.Add(new Label { Text = "Download Manager", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 0, 14, 0) });
        _lblModeNote.AutoSize = true;
        _lblModeNote.Padding = new Padding(0, 8, 0, 0);
        hdr.Controls.Add(_lblModeNote);
        root.Controls.Add(hdr, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 8, 0, 8) };
        var btnPause = NativeUiHelpers.CreateStyledButton("Pause", palette);
        btnPause.Click += (_, _) => WithSelected(id => _svc.Downloads.PauseDownload(id));
        var btnResume = NativeUiHelpers.CreateStyledButton("Resume / Retry", palette, primary: true);
        btnResume.Click += (_, _) => WithSelected(id => { try { _svc.Downloads.ResumeDownload(id); } catch (Exception ex) { MessageBox.Show(this, ex.Message); } });
        var btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette, danger: true);
        btnCancel.Click += (_, _) => WithSelected(id => _svc.Downloads.CancelDownload(id));
        var btnOpenOfficial = NativeUiHelpers.CreateStyledButton("Open Official Page", palette);
        btnOpenOfficial.Click += (_, _) => OpenSelectedOfficialUrl();
        var btnRefresh = NativeUiHelpers.CreateStyledButton("Refresh", palette);
        btnRefresh.Click += (_, _) => RefreshView();
        bar.Controls.AddRange(new Control[] { btnPause, btnResume, btnCancel, btnOpenOfficial, btnRefresh });
        root.Controls.Add(bar, 0, 1);

        _lv.Dock = DockStyle.Fill;
        _lv.Columns.Add("Package", 210);
        _lv.Columns.Add("Version", 95);
        _lv.Columns.Add("Arch", 65);
        _lv.Columns.Add("Status", 105);
        _lv.Columns.Add("Progress", 85);
        _lv.Columns.Add("Speed", 90);
        _lv.Columns.Add("ETA", 75);
        _lv.Columns.Add("Size", 120);
        _lv.Columns.Add("Details / Verification", 320);
        root.Controls.Add(_lv, 0, 2);

        Controls.Add(root);
        _svc.Downloads.ItemUpdated += (_, _) =>
        {
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(RefreshView);
        };
        ApplyTheme(palette);
    }

    private void WithSelected(Action<string> action)
    {
        if (_lv.SelectedItems.Count == 0) return;
        if (_lv.SelectedItems[0].Tag is string taskId) action(taskId);
    }

    private void OpenSelectedOfficialUrl()
    {
        if (_lv.SelectedItems.Count == 0) return;
        var id = _lv.SelectedItems[0].Tag as string;
        var item = _svc.Downloads.GetQueueSnapshot().FirstOrDefault(x => x.TaskId == id);
        if (!string.IsNullOrWhiteSpace(item?.OfficialManualPageUrl))
            try { Process.Start(new ProcessStartInfo { FileName = item.OfficialManualPageUrl, UseShellExecute = true }); } catch { }
    }

    public void RefreshView()
    {
        _lblModeNote.Text = _svc.Settings.Mode == OperatingMode.OfflineTechnician
            ? "Offline Technician Mode active — downloads are blocked."
            : $"Mode A active — Max concurrent downloads: {_svc.Settings.MaxConcurrentDownloads}";
        _lblModeNote.ForeColor = _svc.Settings.Mode == OperatingMode.OfflineTechnician ? _palette.Warning : _palette.TextSecondary;

        string? selectedId = _lv.SelectedItems.Count > 0 ? _lv.SelectedItems[0].Tag as string : null;
        _lv.BeginUpdate();
        _lv.Items.Clear();
        foreach (var d in _svc.Downloads.GetQueueSnapshot().Reverse())
        {
            var lvi = new ListViewItem(d.PackageName) { Tag = d.TaskId };
            lvi.SubItems.Add(d.Version);
            lvi.SubItems.Add(d.Architecture.ToString());
            lvi.SubItems.Add(d.Status.ToString());
            lvi.SubItems.Add(d.TotalBytes > 0 ? $"{d.ProgressPercent:0.0}%" : "-");
            lvi.SubItems.Add(d.Status == DownloadStatus.Downloading ? $"{PackageMetadataHelpers.FormatBytes((long)d.BytesPerSecond)}/s" : "-");
            lvi.SubItems.Add(d.EstimatedRemaining.HasValue && d.Status == DownloadStatus.Downloading ? $"{d.EstimatedRemaining.Value:mm\\:ss}" : "-");
            lvi.SubItems.Add($"{PackageMetadataHelpers.FormatBytes(d.BytesDownloaded)} / {PackageMetadataHelpers.FormatBytes(d.TotalBytes)}");
            lvi.SubItems.Add(d.ErrorMessage ?? d.StatusMessage);
            lvi.ForeColor = d.Status switch
            {
                DownloadStatus.Completed => _palette.Success,
                DownloadStatus.Failed => _palette.Danger,
                DownloadStatus.Paused => _palette.Warning,
                _ => _palette.TextPrimary
            };
            if (d.TaskId == selectedId) lvi.Selected = true;
            _lv.Items.Add(lvi);
        }
        _lv.EndUpdate();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}

public sealed class InstallQueueView : UserControl, IRefreshableView
{
    private readonly AppServices _svc;
    private ThemePalette _palette;
    private readonly DoubleBufferedListView _lv = new();
    private readonly Button _btnStart;
    private readonly Button _btnPause;
    private readonly Button _btnCancel;
    private readonly Label _lblState = new();

    public InstallQueueView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(16);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var hdr = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        hdr.Controls.Add(new Label { Text = "Sequential Installation Queue", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, Padding = new Padding(0, 0, 16, 0) });
        _lblState.AutoSize = true;
        _lblState.Padding = new Padding(0, 8, 0, 0);
        hdr.Controls.Add(_lblState);
        root.Controls.Add(hdr, 0, 0);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 8, 0, 8) };
        _btnStart = NativeUiHelpers.CreateStyledButton("Start Sequential Install", palette, primary: true);
        _btnStart.Click += async (_, _) => await _svc.InstallQueue.StartAsync(safetyConfirmedForDriversAndLegacy: false);

        _btnPause = NativeUiHelpers.CreateStyledButton("Pause After Current", palette);
        _btnPause.Click += (_, _) => _svc.InstallQueue.RequestPause();

        _btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette, danger: true);
        _btnCancel.Click += (_, _) => _svc.InstallQueue.CancelQueue();

        var btnUp = NativeUiHelpers.CreateStyledButton("Move Up", palette);
        btnUp.Click += (_, _) => WithSelected(id => _svc.InstallQueue.MoveItem(id, -1));
        var btnDown = NativeUiHelpers.CreateStyledButton("Move Down", palette);
        btnDown.Click += (_, _) => WithSelected(id => _svc.InstallQueue.MoveItem(id, 1));
        var btnSkip = NativeUiHelpers.CreateStyledButton("Skip", palette);
        btnSkip.Click += (_, _) => WithSelected(id => _svc.InstallQueue.SkipItem(id));
        var btnRetry = NativeUiHelpers.CreateStyledButton("Retry Failed", palette);
        btnRetry.Click += (_, _) => WithSelected(id => _svc.InstallQueue.RetryItem(id));
        var btnRemove = NativeUiHelpers.CreateStyledButton("Remove", palette);
        btnRemove.Click += (_, _) => { WithSelected(id => _svc.InstallQueue.RemoveItem(id)); RefreshView(); };
        var btnClear = NativeUiHelpers.CreateStyledButton("Clear Completed", palette);
        btnClear.Click += (_, _) => { _svc.InstallQueue.ClearCompleted(); RefreshView(); };

        bar.Controls.AddRange(new Control[] { _btnStart, _btnPause, _btnCancel, btnUp, btnDown, btnSkip, btnRetry, btnRemove, btnClear });
        root.Controls.Add(bar, 0, 1);

        _lv.Dock = DockStyle.Fill;
        _lv.Columns.Add("#", 35);
        _lv.Columns.Add("Application", 210);
        _lv.Columns.Add("Version", 95);
        _lv.Columns.Add("Type", 110);
        _lv.Columns.Add("Status", 150);
        _lv.Columns.Add("Started", 85);
        _lv.Columns.Add("Completed", 85);
        _lv.Columns.Add("Result & Verification Evidence", 350);
        root.Controls.Add(_lv, 0, 2);

        Controls.Add(root);

        _svc.InstallQueue.ItemChanged += (_, _) => { if (IsHandleCreated && !IsDisposed) BeginInvoke(RefreshView); };
        _svc.InstallQueue.RunningStateChanged += (_, _) => { if (IsHandleCreated && !IsDisposed) BeginInvoke(RefreshView); };
        ApplyTheme(palette);
    }

    private void WithSelected(Action<string> action)
    {
        if (_lv.SelectedItems.Count == 0) return;
        if (_lv.SelectedItems[0].Tag is string id) action(id);
    }

    public void RefreshView()
    {
        _btnStart.Enabled = !_svc.InstallQueue.IsRunning;
        _btnPause.Enabled = _svc.InstallQueue.IsRunning;
        _btnCancel.Enabled = _svc.InstallQueue.IsRunning;
        _lblState.Text = _svc.InstallQueue.IsRunning
            ? (_svc.InstallQueue.IsPaused ? "Pausing after current installer..." : "Installing sequentially (1 at a time)...")
            : "Idle — Queue is automatically saved across restarts.";
        _lblState.ForeColor = _svc.InstallQueue.IsRunning ? _palette.Accent : _palette.TextSecondary;

        _lv.BeginUpdate();
        _lv.Items.Clear();
        int idx = 1;
        foreach (var q in _svc.InstallQueue.GetQueueSnapshot())
        {
            var lvi = new ListViewItem(idx++.ToString()) { Tag = q.QueueItemId };
            lvi.SubItems.Add(q.PackageName);
            lvi.SubItems.Add(q.DetectedVersion ?? q.Version);
            lvi.SubItems.Add(q.PackageType.ToString());
            lvi.SubItems.Add(q.Status.ToString());
            lvi.SubItems.Add(q.StartedAtUtc?.ToLocalTime().ToString("HH:mm:ss") ?? "-");
            lvi.SubItems.Add(q.CompletedAtUtc?.ToLocalTime().ToString("HH:mm:ss") ?? "-");
            lvi.SubItems.Add(q.ResultMessage);
            lvi.ForeColor = q.Status switch
            {
                InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled => _palette.Success,
                InstallStatus.Failed => _palette.Danger,
                InstallStatus.RebootRequired or InstallStatus.ActivationRequired or InstallStatus.ManualActionRequired => _palette.Warning,
                _ => _palette.TextPrimary
            };
            _lv.Items.Add(lvi);
        }
        _lv.EndUpdate();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}
