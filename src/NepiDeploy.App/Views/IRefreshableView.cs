using NepiDeploy.App.Theme;

namespace NepiDeploy.App.Views;

public interface IRefreshableView
{
    void RefreshView();
    void ApplyTheme(ThemePalette palette);
}
