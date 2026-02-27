using LicenPro.Models.Utils;
using LicenPro.SDK;

using LicenPro.Utilities;
using System.Text.Json;

namespace WinFormsApp1
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            try
            {
                // Initialize SDK configuration from licenpro.settings.json
                InitializeSdk();

                ApplicationConfiguration.Initialize();
                Application.Run(new Form1());
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Startup Error:\n\n{ex.Message}\n\n{ex.StackTrace}",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void InitializeSdk()
        {
            try
            {
                // Try to find and load the settings file
                var settingsPath = FindSettingsFile();
                
                if (settingsPath != null && File.Exists(settingsPath))
                {
                    var json = File.ReadAllText(settingsPath);
                    var docOptions = new JsonDocumentOptions 
                    { 
                        CommentHandling = JsonCommentHandling.Skip,
                        AllowTrailingCommas = true
                    };
                    var doc = JsonDocument.Parse(json, docOptions);

                    var serializerOptions = new JsonSerializerOptions 
                    { 
                        PropertyNameCaseInsensitive = true,
                        ReadCommentHandling = JsonCommentHandling.Skip,
                        AllowTrailingCommas = true
                    };

                    // Load SDK settings (LicenPro section)
                    if (doc.RootElement.TryGetProperty("LicenPro", out var licenProSection))
                    {
                        var settings = JsonSerializer.Deserialize<SdkSettings>(
                            licenProSection.GetRawText(),
                            serializerOptions
                        );
                        
                        if (settings != null)
                        {
                            SdkConfiguration.Initialize(settings);
                        }
                    }

                    // Load licensing secrets (LicensingSecrets section)
                    if (doc.RootElement.TryGetProperty("LicensingSecrets", out var secretsSection))
                    {
                        var secrets = JsonSerializer.Deserialize<LicensingSecrets>(
                            secretsSection.GetRawText(),
                            serializerOptions
                        );
                        
                        if (secrets != null)
                        {
                            LicenseUtils.LoadLicensingSecrets(secrets);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Warning: Failed to load SDK configuration.\n\n{ex.Message}\n\nThe application will work in offline mode only.",
                    "Configuration Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
            }
        }

        private static string? FindSettingsFile()
        {
            var possiblePaths = new[]
            {
                "licenpro.settings.json",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "licenpro.settings.json"),
                "appsettings.json",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json")
            };

            return possiblePaths.FirstOrDefault(File.Exists);
        }
    }
}
