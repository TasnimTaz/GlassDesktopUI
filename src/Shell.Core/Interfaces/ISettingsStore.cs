using Shell.Core.Models;

namespace Shell.Core.Interfaces;

public interface ISettingsStore
{
    string SettingsPath { get; }
    event EventHandler<AppSettings>? SettingsChanged;
    AppSettings Load();
    void Save(AppSettings settings);
}
