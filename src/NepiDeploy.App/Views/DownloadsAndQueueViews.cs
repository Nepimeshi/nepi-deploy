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
    private readonly DataGridView _grid;
    private readonly Label _lblModeNote = new();

    public DownloadsView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(18, 12, 18, 14);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 10) };
        var btnPause = NativeUiHelpers.CreateStyledButton("Pause", palette, height: 32);
        btnPause.Click += (_, _) => WithSelected(id => _svc.Downloads.PauseDownload(id));
        var btnResume = NativeUiHelpers.CreateStyledButton("Resume / Retry", palette, primary: true, height: 32);
        btnResume.Click += (_, _) => WithSelected(id => { try { _svc.Downloads.ResumeDownload(id); } catch (Exception ex) { MessageBox.Show(this, ex.Message); } });
        var btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette, danger: true, height: 32);
        btnCancel.Click += (_, _) => WithSelected(id => _svc.Downloads.CancelDownload(id));
        var btnOpenOfficial = NativeUiHelpers.CreateStyledButton("Official Page", palette, height: 32);
        btnOpenOfficial.Click += (_, _) => OpenSelectedOfficialUrl();
        var btnRefresh = NativeUiHelpers.CreateStyledButton("Refresh", palette, height: 32);
        btnRefresh.Click += (_, _) => RefreshView();

        _lblModeNote.UseMnemonic = false;
        _lblModeNote.AutoSize = true;
        _lblModeNote.Padding = new Padding(12, 7, 0, 0);
        bar.Controls.AddRange(new Control[] { btnResume, btnPause, btnCancel, btnOpenOfficial, btnRefresh, _lblModeNote });
        root.Controls.Add(bar, 0, 0);

        _grid = NativeUiHelpers.CreateModernGrid(palette);
        _grid.Columns.Add("pkg", "Package");
        _grid.Columns.Add("ver", "Version");
        _grid.Columns.Add("arch", "Arch");
        _grid.Columns.Add("status", "Status");
        _grid.Columns.Add("prog", "Progress");
        _grid.Columns.Add("speed", "Speed / ETA");
        _grid.Columns.Add("size", "Size");
        _grid.Columns.Add("details", "Verification / Details");
        _grid.Columns["pkg"]!.FillWeight = 22;
        _grid.Columns["ver"]!.FillWeight = 10;
        _grid.Columns["arch"]!.FillWeight = 7;
        _grid.Columns["status"]!.FillWeight = 11;
        _grid.Columns["prog"]!.FillWeight = 8;
        _grid.Columns["speed"]!.FillWeight = 12;
        _grid.Columns["size"]!.FillWeight = 12;
        _grid.Columns["details"]!.FillWeight = 28;
        root.Controls.Add(_grid, 0, 1);

        Controls.Add(root);
        _svc.Downloads.ItemUpdated += (_, _) => { if (IsHandleCreated && !IsDisposed) BeginInvoke(RefreshView); };
        ApplyTheme(palette);
    }

    private void WithSelected(Action<string> action)
    {
        if (_grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].Tag is string id) action(id);
    }

    private void OpenSelectedOfficialUrl()
    {
        if (_grid.SelectedRows.Count == 0) return;
        var id = _grid.SelectedRows[0].Tag as string;
        var item = _svc.Downloads.GetQueueSnapshot().FirstOrDefault(x => x.TaskId == id);
        if (!string.IsNullOrWhiteSpace(item?.OfficialManualPageUrl))
            try { Process.Start(new ProcessStartInfo { FileName = item.OfficialManualPageUrl, UseShellExecute = true }); } catch { }
    }

    public void RefreshView()
    {
        bool online = _svc.IsNetworkLikelyAvailable();
        _lblModeNote.Text = online
            ? $"Internet available • Max concurrent downloads: {_svc.Settings.MaxConcurrentDownloads}"
            : "No internet detected — previously downloaded packages remain ready offline.";
        _lblModeNote.ForeColor = online ? _palette.TextSecondary : _palette.Warning;

        string? selectedId = _grid.SelectedRows.Count > 0 ? _grid.SelectedRows[0].Tag as string : null;
        _grid.Rows.Clear();
        foreach (var d in _svc.Downloads.GetQueueSnapshot().Reverse())
        {
            var spd = d.Status == DownloadStatus.Downloading
                ? $"{PackageMetadataHelpers.FormatBytes((long)d.BytesPerSecond)}/s" + (d.EstimatedRemaining.HasValue ? $" ({d.EstimatedRemaining.Value:mm\\:ss})" : "")
                : "-";
            int idx = _grid.Rows.Add(
                d.PackageName,
                d.Version,
                d.Architecture.ToString(),
                d.Status.ToString(),
                d.TotalBytes > 0 ? $"{d.ProgressPercent:0.0}%" : "-",
                spd,
                $"{PackageMetadataHelpers.FormatBytes(d.BytesDownloaded)} / {PackageMetadataHelpers.FormatBytes(d.TotalBytes)}",
                d.ErrorMessage ?? d.StatusMessage
            );
            var row = _grid.Rows[idx];
            row.Tag = d.TaskId;
            row.Cells["status"].Style.ForeColor = d.Status switch
            {
                DownloadStatus.Completed => _palette.Success,
                DownloadStatus.Failed => _palette.Danger,
                DownloadStatus.Paused => _palette.Warning,
                _ => _palette.Accent
            };
            if (d.TaskId == selectedId) row.Selected = true;
        }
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
    private readonly DataGridView _grid;
    private readonly Button _btnStart;
    private readonly Button _btnPause;
    private readonly Button _btnCancel;
    private readonly Label _lblState = new();

    public InstallQueueView(AppServices svc, ThemePalette palette)
    {
        _svc = svc;
        _palette = palette;
        Dock = DockStyle.Fill;
        Padding = new Padding(18, 12, 18, 14);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 10) };
        _btnStart = NativeUiHelpers.CreateStyledButton("Start Sequential Install", palette, primary: true, height: 32);
        _btnStart.Click += async (_, _) => await _svc.InstallQueue.StartAsync(safetyConfirmedForDriversAndLegacy: false);

        _btnPause = NativeUiHelpers.CreateStyledButton("Pause After Current", palette, height: 32);
        _btnPause.Click += (_, _) => _svc.InstallQueue.RequestPause();

        _btnCancel = NativeUiHelpers.CreateStyledButton("Cancel", palette, danger: true, height: 32);
        _btnCancel.Click += (_, _) => _svc.InstallQueue.CancelQueue();

        var btnUp = NativeUiHelpers.CreateStyledButton("Move Up", palette, height: 32);
        btnUp.Click += (_, _) => WithSelected(id => _svc.InstallQueue.MoveItem(id, -1));
        var btnDown = NativeUiHelpers.CreateStyledButton("Move Down", palette, height: 32);
        btnDown.Click += (_, _) => WithSelected(id => _svc.InstallQueue.MoveItem(id, 1));
        var btnSkip = NativeUiHelpers.CreateStyledButton("Skip", palette, height: 32);
        btnSkip.Click += (_, _) => WithSelected(id => _svc.InstallQueue.SkipItem(id));
        var btnRetry = NativeUiHelpers.CreateStyledButton("Retry Failed", palette, height: 32);
        btnRetry.Click += (_, _) => WithSelected(id => _svc.InstallQueue.RetryItem(id));
        var btnRemove = NativeUiHelpers.CreateStyledButton("Remove", palette, height: 32);
        btnRemove.Click += (_, _) => { WithSelected(id => _svc.InstallQueue.RemoveItem(id)); RefreshView(); };
        var btnClear = NativeUiHelpers.CreateStyledButton("Clear Completed", palette, height: 32);
        btnClear.Click += (_, _) => { _svc.InstallQueue.ClearCompleted(); RefreshView(); };

        _lblState.UseMnemonic = false;
        _lblState.AutoSize = true;
        _lblState.Padding = new Padding(10, 7, 0, 0);
        bar.Controls.AddRange(new Control[] { _btnStart, _btnPause, _btnCancel, btnUp, btnDown, btnSkip, btnRetry, btnRemove, btnClear, _lblState });
        root.Controls.Add(bar, 0, 0);

        _grid = NativeUiHelpers.CreateModernGrid(palette);
        _grid.Columns.Add("ord", "#");
        _grid.Columns.Add("app", "Application");
        _grid.Columns.Add("ver", "Version");
        _grid.Columns.Add("type", "Type");
        _grid.Columns.Add("status", "Status");
        _grid.Columns.Add("time", "Time");
        _grid.Columns.Add("result", "Result & Verification Evidence");
        _grid.Columns["ord"]!.Width = 42;
        _grid.Columns["ord"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
        _grid.Columns["app"]!.FillWeight = 22;
        _grid.Columns["ver"]!.FillWeight = 11;
        _grid.Columns["type"]!.FillWeight = 12;
        _grid.Columns["status"]!.FillWeight = 16;
        _grid.Columns["time"]!.FillWeight = 11;
        _grid.Columns["result"]!.FillWeight = 32;
        root.Controls.Add(_grid, 0, 1);

        Controls.Add(root);
        _svc.InstallQueue.ItemChanged += (_, _) => { if (IsHandleCreated && !IsDisposed) BeginInvoke(RefreshView); };
        _svc.InstallQueue.RunningStateChanged += (_, _) => { if (IsHandleCreated && !IsDisposed) BeginInvoke(RefreshView); };
        ApplyTheme(palette);
    }

    private void WithSelected(Action<string> action)
    {
        if (_grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].Tag is string id) action(id);
    }

    public void RefreshView()
    {
        _btnStart.Enabled = !_svc.InstallQueue.IsRunning;
        _btnPause.Enabled = _svc.InstallQueue.IsRunning;
        _btnCancel.Enabled = _svc.InstallQueue.IsRunning;
        _lblState.Text = _svc.InstallQueue.IsRunning
            ? (_svc.InstallQueue.IsPaused ? "Pausing after current installer..." : "Installing sequentially...")
            : "Queue saved automatically across restarts.";
        _lblState.ForeColor = _svc.InstallQueue.IsRunning ? _palette.Accent : _palette.TextSecondary;

        _grid.Rows.Clear();
        int i = 1;
        foreach (var q in _svc.InstallQueue.GetQueueSnapshot())
        {
            var t = q.CompletedAtUtc?.ToLocalTime().ToString("HH:mm:ss") ?? q.StartedAtUtc?.ToLocalTime().ToString("HH:mm:ss") ?? "-";
            int idx = _grid.Rows.Add(i++, q.PackageName, q.DetectedVersion ?? q.Version, q.PackageType.ToString(), q.Status.ToString(), t, q.ResultMessage);
            var row = _grid.Rows[idx];
            row.Tag = q.QueueItemId;
            row.Cells["status"].Style.ForeColor = q.Status switch
            {
                InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled => _palette.Success,
                InstallStatus.Failed => _palette.Danger,
                InstallStatus.RebootRequired or InstallStatus.ActivationRequired or InstallStatus.ManualActionRequired => _palette.Warning,
                _ => _palette.TextPrimary
            };
        }
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.WindowBg;
        ForeColor = palette.TextPrimary;
        NativeUiHelpers.ApplyThemeRecursive(this, palette);
    }
}
