using Shell.Core.Models;

namespace Shell.Core.Interfaces;

public interface ISettingsStore
{
    string SettingsPath { get; }
    AppSettings Load();
    void Save(AppSettings settings);
}
