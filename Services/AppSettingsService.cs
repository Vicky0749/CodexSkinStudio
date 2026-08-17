using System.Text.Json;
using CodexSkinStudio.Models;
using Windows.Security.Credentials;
using Windows.Storage;

namespace CodexSkinStudio.Services;

public sealed class AppSettingsService
{
    private const string SettingsFileName = "settings.json";
    private const string VaultResource = "CodexSkinStudio.ImageApi";
    private const string VaultUser = "default";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public async Task<AppSettings> LoadAsync()
    {
        try
        {
            var file = await ApplicationData.Current.LocalFolder.GetFileAsync(SettingsFileName);
            var json = await FileIO.ReadTextAsync(file);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public async Task SaveAsync(AppSettings settings, string? apiKey)
    {
        var file = await ApplicationData.Current.LocalFolder.CreateFileAsync(
            SettingsFileName,
            CreationCollisionOption.ReplaceExisting);
        await FileIO.WriteTextAsync(file, JsonSerializer.Serialize(settings, JsonOptions));

        if (settings.RememberApiKey && !string.IsNullOrWhiteSpace(apiKey))
        {
            SaveApiKey(apiKey.Trim());
        }
        else if (!settings.RememberApiKey)
        {
            DeleteApiKey();
        }
    }

    public string? ReadApiKey()
    {
        try
        {
            var credential = new PasswordVault().Retrieve(VaultResource, VaultUser);
            credential.RetrievePassword();
            return credential.Password;
        }
        catch
        {
            return null;
        }
    }

    private static void SaveApiKey(string apiKey)
    {
        DeleteApiKey();
        new PasswordVault().Add(new PasswordCredential(VaultResource, VaultUser, apiKey));
    }

    private static void DeleteApiKey()
    {
        try
        {
            var vault = new PasswordVault();
            foreach (var credential in vault.FindAllByResource(VaultResource))
            {
                vault.Remove(credential);
            }
        }
        catch
        {
        }
    }
}
