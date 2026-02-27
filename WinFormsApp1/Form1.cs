using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Text;
using System.Text.Json;
using LicenPro.Exceptions;

namespace WinFormsApp1
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }
        
        private void btnBrowseLicense_Click(object? sender, EventArgs e)
        {
            try

            {
               
                OpenFileDialog openFileDialog = new OpenFileDialog();
                openFileDialog.ShowHelp = true; // Fix for dialog freeze issue
                openFileDialog.Filter = "LicenPro Binary License (*.bin)|*.bin|Legacy License Files (*.lic)|*.lic|All Files (*.*)|*.*";
                openFileDialog.Title = "Select LicenPro Binary License File (.bin)";
                openFileDialog.RestoreDirectory = true;

                DialogResult result = openFileDialog.ShowDialog(this);
                if (result == DialogResult.OK)
                {
                    txtLicenseFile.Text = openFileDialog.FileName;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnBrowsePublicKey_Click(object? sender, EventArgs e)
        {
            try
            {
                OpenFileDialog openFileDialog = new OpenFileDialog();
                openFileDialog.ShowHelp = true; // Fix for dialog freeze issue
                openFileDialog.Filter = "Key Files (*.pem;*.key;*.txt)|*.pem;*.key;*.txt|All Files (*.*)|*.*";
                openFileDialog.Title = "Select Public Key File";
                openFileDialog.RestoreDirectory = true;

                DialogResult result = openFileDialog.ShowDialog(this);
                if (result == DialogResult.OK)
                {
                    string content = File.ReadAllText(openFileDialog.FileName);
                    txtPublicKey.Text = StripPemHeaders(content);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void btnValidate_Click(object? sender, EventArgs e)
        {
            try
            {
                // Validate inputs
                if (string.IsNullOrWhiteSpace(txtLicenseFile.Text))
                {
                    MessageBox.Show("Please select a license file.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!File.Exists(txtLicenseFile.Text))
                {
                    MessageBox.Show("License file not found.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Warn if not a .bin file
                var ext = Path.GetExtension(txtLicenseFile.Text).ToLowerInvariant();
                if (ext != ".bin")
                {
                    var result = MessageBox.Show(
                        "Warning: The selected file does not have a .bin extension.\n\n" +
                        "This validator requires a LicenPro binary license file (.bin).\n\n" +
                        "If you have a .lic or JSON file from the dashboard, you need to download the binary format instead.\n\n" +
                        "Do you want to continue anyway?",
                        "Wrong File Type",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (result == DialogResult.No)
                        return;
                }

                if (string.IsNullOrWhiteSpace(txtPublicKey.Text))
                {
                    MessageBox.Show("Please enter or load a public key.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtUserName.Text))
                {
                    MessageBox.Show("Please enter the username.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtLicenseKey.Text))
                {
                    MessageBox.Show("Please enter the license key.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Read license file
                byte[] licenseData = LoadLicenseData(txtLicenseFile.Text);
                string publicKey = txtPublicKey.Text.Trim();
                string userName = txtUserName.Text.Trim();
                string licenseKey = txtLicenseKey.Text.Trim();

                // IMPORTANT: Configure SDK BEFORE any validation or API calls
                var secrets = new LicenPro.Models.Utils.LicensingSecrets
                {
                    PublicKey = publicKey,
                    PrivateKey = ""
                };
                LicenPro.Utilities.LicenseUtils.LoadLicensingSecrets(secrets);

                // Configure server endpoint
                var settings = new LicenPro.Models.Utils.SdkSettings
                {
                    // Local API: "https://localhost:7138/api"
                    ServerBaseEndpoint = "https://licenpro.runasp.net/api"
                };
                LicenPro.SDK.SdkConfiguration.Initialize(settings);

                // Validate the license offline first (signature + structure)
                var offlineResult = await LicenPro.SDK.LicenseManager.LoadLicenseAsync(licenseData, LicenPro.Enums.ValidationMode.Offline);

                if (offlineResult.Status != LicenPro.Enums.LicenseStatus.Valid || offlineResult.License == null)
                {
                    var msg = LicenPro.SDK.LicenseManager.LastErrorMessage
                              ?? offlineResult.Exception?.Message
                              ?? $"License validation failed. Status: {offlineResult.Status}";

                    MessageBox.Show(msg, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    UpdateStatus("Validation failed", Color.Red);
                    return;
                }

                // Validate online to get server-side enforcement (DeviceBlocked, revoked, expired, etc.)
                var loadResult = await LicenPro.SDK.LicenseManager.LoadLicenseAsync(licenseData, LicenPro.Enums.ValidationMode.Online);

                if (loadResult.Status != LicenPro.Enums.LicenseStatus.Valid || loadResult.License == null)
                {
                    var msg = LicenPro.SDK.LicenseManager.LastErrorMessage
                              ?? loadResult.Exception?.Message
                              ?? $"Online validation failed. Status: {loadResult.Status}";

                    var title = msg.Contains("blocked", StringComparison.OrdinalIgnoreCase) ? "Device Blocked" : "Validation Failed";
                    var icon = msg.Contains("blocked", StringComparison.OrdinalIgnoreCase) ? MessageBoxIcon.Stop : MessageBoxIcon.Warning;

                    MessageBox.Show(msg, title, MessageBoxButtons.OK, icon);

                    if (msg.Contains("blocked", StringComparison.OrdinalIgnoreCase))
                    {
                        UpdateStatus("DEVICE BLOCKED", Color.DarkRed);
                        pnlStatus.BackColor = Color.FromArgb(254, 202, 202);
                    }
                    else
                    {
                        UpdateStatus("Validation failed", Color.Red);
                    }

                    return;
                }

                if (loadResult.Status == LicenPro.Enums.LicenseStatus.Valid && loadResult.License != null)
                {
                    var license = loadResult.License;

                    // Check if it's a Perpetual license
                    if (license is not LicenPro.Models.License.PerpetualLicense)
                    {
                        MessageBox.Show(
                            $"License type mismatch.\n\n" +
                            $"Expected: Perpetual License\n" +
                            $"Actual: {license.Type}\n\n" +
                            $"Please use the correct validator for {license.Type} licenses.",
                            "Wrong License Type",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                        UpdateStatus($"Wrong type: {license.Type}", Color.Orange);
                        return;
                    }

                    // Cast to PerpetualLicense to access UserName
                    var perpetualLicense = license as LicenPro.Models.License.PerpetualLicense;
                    if (perpetualLicense == null)
                    {
                        MessageBox.Show(
                            "License loaded but could not be cast to PerpetualLicense.",
                            "Type Error",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                        return;
                    }

                    // Check credentials match
                    bool userNameMatches = perpetualLicense.UserName == userName;
                    bool licenseKeyMatches = license.LicenseKey == licenseKey;

                    if (!userNameMatches || !licenseKeyMatches)
                    {
                        var credentialErrors = new List<string>();
                        if (!userNameMatches)
                        {
                            credentialErrors.Add($"  Username: Expected '{perpetualLicense.UserName}', got '{userName}'");
                        }
                        if (!licenseKeyMatches)
                        {
                            credentialErrors.Add($"  License Key: Expected '{license.LicenseKey}', got '{licenseKey}'");
                        }

                        MessageBox.Show(
                            $"License file is valid but credentials don't match!\n\n" +
                            $"Mismatches:\n{string.Join("\n", credentialErrors)}\n\n" +
                            $"Please check your inputs and try again.",
                            "Credentials Mismatch",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                        UpdateStatus("Credentials don't match", Color.Orange);
                        return;
                    }

                    // All checks passed - license is valid!
                    DisplayResult(LicenPro.Enums.LicenseStatus.Valid);
                }
                else
                {
                    // License validation failed - show specific error
                    var errorMsg = loadResult.Exception?.Message ?? $"Status: {loadResult.Status}";
                    throw new InvalidLicenseFormatException($"License validation failed: {errorMsg}");
                }

                // If valid, connect session and activate device for online tracking
                if (LicenPro.SDK.LicenseManager.Current != null && LicenPro.SDK.LicenseManager.Current.LicenseKey == licenseKey)
                {
                    try
                    {
                        // Get IP address
                        string ipAddress = await GetIPAddressAsync();

                        // Activate device with correct username and IP
                        var activationResult = await ActivateDeviceWithDetailsAsync(licenseKey, userName, ipAddress);
                        if (activationResult)
                        {
                            MessageBox.Show("Device activated successfully.", "Activation", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        else
                        {
                            MessageBox.Show("Device activation failed - license may be at seat limit.", "Activation Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }

                        // For Perpetual licenses, we also do session tracking (not just device activation)
                        // Session tracking provides real-time monitoring and heartbeat
                        await ConnectSessionAsync(licenseKey, userName);
                    }
                    catch (HttpRequestException ex) when (ex.Message.Contains("Unauthorized"))
                    {
                        // API key not configured or invalid - skip online features
                        MessageBox.Show(
                            "License is valid for offline use.\n\n" +
                            "Note: Online activation and session tracking require a valid API key.\n" +
                            "The license will work offline without these features.",
                            "Offline Mode",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information
                        );
                    }
                }
            }
            catch (InvalidLicenseFormatException ex)
            {
                // Show detailed diagnostic info
                var filePath = txtLicenseFile.Text;
                var fileInfo = GetFileDiagnosticInfo(filePath);

                MessageBox.Show(
                    $"Invalid license format.\n\n" +
                    $"Error: {ex.Message}\n\n" +
                    $"File Info:\n{fileInfo}\n\n" +
                    "This validator expects a LicenPro generated binary license file (.bin).\n\n" +
                    "TROUBLESHOOTING:\n" +
                    "1. Make sure you downloaded the file from Dashboard → License → Download\n" +
                    "2. The file should be ~300-1000 bytes (not a text file)\n" +
                    "3. Check that you're using the matching Public Key from Product Settings\n" +
                    "4. Verify the Username and License Key match the license",
                    "Invalid License Format",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                UpdateStatus("Invalid license format", Color.Red);
            }
            catch (LicenPro.Exceptions.InvalidLicenseSignatureException ex)
            {
                // Signature verification failed - wrong public key
                MessageBox.Show(
                    $"License signature verification failed!\n\n" +
                    $"Error: {ex.Message}\n\n" +
                    "This means the Public Key you entered does NOT match the key used to sign this license.\n\n" +
                    "LIKELY CAUSES:\n" +
                    "1. Wrong Public Key - Get the correct key from Dashboard → Product Settings → RSA Keys\n" +
                    "2. License signed with different product's keys\n" +
                    "3. Keys were regenerated after this license was created\n\n" +
                    "SOLUTION:\n" +
                    "1. Go to Dashboard → Products → Your Product → Settings\n" +
                    "2. Copy the EXACT Public Key shown there\n" +
                    "3. Paste it in the Public Key field (remove any PEM headers like 'BEGIN PUBLIC KEY')",
                    "Signature Mismatch - Wrong Public Key",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                UpdateStatus("Wrong public key", Color.Red);
            }
            catch (LicenPro.Exceptions.LicenseValidationException ex)
            {
                // Check if device is blocked
                var friendly = LicenPro.SDK.LicenseManager.LastErrorMessage ?? ex.Message;
                if (friendly.Contains("blocked", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        $"DEVICE BLOCKED\n\n" +
                        $"This device has been blocked from using this license.\n\n" +
                        $"Reason: {friendly}\n\n" +
                        $"Contact your administrator for assistance.",
                        "Device Blocked",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Stop);
                    UpdateStatus("DEVICE BLOCKED", Color.DarkRed);
                    pnlStatus.BackColor = Color.FromArgb(254, 202, 202);
                }
                else
                {
                    MessageBox.Show(
                        $"License validation failed.\n\n" +
                        $"Error: {friendly}",
                        "Validation Failed",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    UpdateStatus("Validation failed", Color.Red);
                }
            }
        }

        private static byte[] LoadLicenseData(string filePath)
        {
            var data = File.ReadAllBytes(filePath);
            if (data.Length == 0)
                throw new InvalidLicenseFormatException("License file is empty.");

            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            
            // If it's a .bin file, trust it as binary and return as-is
            if (ext == ".bin")
            {
                // Quick sanity check - binary license files should be > 100 bytes and contain null bytes
                if (data.Length < 50)
                    throw new InvalidLicenseFormatException($".bin file is too small ({data.Length} bytes). Expected 300+ bytes for a valid license.");
                
                return data;
            }
            
            // For non-.bin files, try to detect and decode
            var looksLikeText = true;
            var sampleLen = Math.Min(data.Length, 2048);
            for (var i = 0; i < sampleLen; i++)
            {
                var b = data[i];
                if (b == 0)
                {
                    looksLikeText = false;
                    break;
                }
                if (b < 9 || (b > 13 && b < 32))
                {
                    looksLikeText = false;
                    break;
                }
            }

            if (!looksLikeText)
                return data;

            var rawText = Encoding.UTF8.GetString(data);
            var text = rawText.Trim();

            if (text.StartsWith("{"))
            {
                if (text.Contains("\"Type\"", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidLicenseFormatException("Selected file appears to be raw license JSON (not a signed/encrypted LicenPro binary license). Please download/export the binary license file.");

                var extracted = TryExtractBase64FromJson(text);
                if (!string.IsNullOrWhiteSpace(extracted))
                    text = extracted;
            }

            text = NormalizeBase64Text(text);

            try
            {
                var decoded = Convert.FromBase64String(text);
                return decoded.Length > 0 ? decoded : data;
            }
            catch (FormatException)
            {
                throw new InvalidLicenseFormatException("Selected file looks like plain text, not a LicenPro binary license.");
            }
        }

        private static string NormalizeBase64Text(string text)
        {
            var t = text.Trim();

            if (t.StartsWith('"') && t.EndsWith('"') && t.Length >= 2)
                t = t[1..^1];

            if (t.StartsWith("-----BEGIN", StringComparison.OrdinalIgnoreCase))
            {
                var lines = t.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                t = string.Join("", lines.Where(l => !l.StartsWith("-----", StringComparison.OrdinalIgnoreCase)));
            }

            var sb = new StringBuilder(t.Length);
            foreach (var ch in t)
            {
                if (!char.IsWhiteSpace(ch))
                    sb.Append(ch);
            }
            return sb.ToString();
        }

        private static string GetFileDiagnosticInfo(string filePath)
        {
            try
            {
                var fi = new FileInfo(filePath);
                var data = File.ReadAllBytes(filePath);
                var sb = new StringBuilder();
                
                sb.AppendLine($"  Path: {filePath}");
                sb.AppendLine($"  Size: {data.Length} bytes");
                sb.AppendLine($"  Extension: {Path.GetExtension(filePath)}");
                
                if (data.Length > 0)
                {
                    // Show first 50 bytes as hex
                    var previewLen = Math.Min(data.Length, 50);
                    var hexBytes = data.Take(previewLen).Select(b => $"{b:X2}");
                    sb.AppendLine($"  First {previewLen} bytes (hex): {string.Join(" ", hexBytes)}");
                    
                    // Check if binary or text
                    var nullBytes = data.Take(100).Count(b => b == 0);
                    var highBytes = data.Take(100).Count(b => b > 127);
                    sb.AppendLine($"  Null bytes in first 100: {nullBytes}");
                    sb.AppendLine($"  High bytes (>127) in first 100: {highBytes}");
                    
                    // Try to detect content type
                    if (data.Length > 10)
                    {
                        var firstChar = (char)data[0];
                        if (firstChar == '{')
                            sb.AppendLine("  Content appears to be: JSON text");
                        else if (firstChar == '-')
                            sb.AppendLine("  Content appears to be: PEM/Base64 wrapped");
                        else if (data.Take(100).Any(b => b == 0))
                            sb.AppendLine("  Content appears to be: Binary data");
                        else
                            sb.AppendLine("  Content appears to be: Text/ASCII");
                    }
                }
                
                return sb.ToString();
            }
            catch (Exception ex)
            {
                return $"  Error reading file: {ex.Message}";
            }
        }

        private static string? TryExtractBase64FromJson(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.ValueKind != JsonValueKind.Object)
                    return null;

                var candidates = new[] { "license", "licenseData", "data", "payload", "content" };
                foreach (var name in candidates)
                {
                    if (root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
                        return prop.GetString();
                }

                if (root.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object)
                {
                    foreach (var name in candidates)
                    {
                        if (result.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
                            return prop.GetString();
                    }
                }
            }
            catch
            {
                return null;
            }

            return null;
        }

        private async Task ConnectSessionAsync(string licenseKey, string userName)
        {
            try
            {
                // Connect session (this starts heartbeat automatically)
                var sessionResult = await LicenPro.SDK.SessionManager.ConnectAsync(licenseKey, userName);

                if (sessionResult.Success)
                {
                    // Subscribe to heartbeat events
                    LicenPro.SDK.SessionManager.HeartbeatSent += OnHeartbeatSent;
                    LicenPro.SDK.SessionManager.SessionDisconnected += OnSessionDisconnected;

                    UpdateSessionInfo(sessionResult.SessionId, sessionResult.HeartbeatIntervalSeconds, 1);
                    MessageBox.Show($"Session connected!\n\nSession ID: {sessionResult.SessionId}\nHeartbeat Interval: {sessionResult.HeartbeatIntervalSeconds}s",
                        "Session Connected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show($"Session connection failed:\n{sessionResult.Message}",
                        "Session Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Session error: {ex.Message}", "Session Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnHeartbeatSent(object? sender, LicenPro.SDK.HeartbeatEventArgs e)
        {
            if (InvokeRequired)
            {
                Invoke(() => OnHeartbeatSent(sender, e));
                return;
            }

            UpdateSessionInfo(LicenPro.SDK.SessionManager.CurrentSessionId, 0, e.ActiveSessionsCount);
            lblValidationTime.Text = $"Last Heartbeat: {DateTime.Now:HH:mm:ss} | Status: {e.Status}";
        }

        private void OnSessionDisconnected(object? sender, LicenPro.SDK.SessionDisconnectedEventArgs e)
        {
            if (InvokeRequired)
            {
                Invoke(() => OnSessionDisconnected(sender, e));
                return;
            }

            UpdateStatus("Session Disconnected", Color.Orange);
            MessageBox.Show($"Session disconnected by server.\n\nReason: {e.Reason}\n{e.Message}",
                "Session Disconnected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void UpdateSessionInfo(Guid? sessionId, int heartbeatInterval, int activeSessions)
        {
            // Update UI with session info - you may need to add labels for these
            var sessionInfo = $"Session: {(sessionId.HasValue ? sessionId.Value.ToString()[..8] + "..." : "N/A")} | Active Sessions: {activeSessions}";
            lblValidationTime.Text = sessionInfo;
        }

        private void DisplayResult(LicenPro.Enums.LicenseStatus status)
        {
            switch (status)
            {
                case LicenPro.Enums.LicenseStatus.Valid:
                    UpdateStatus("License is VALID!", Color.Green);
                    pnlStatus.BackColor = Color.FromArgb(220, 252, 231);
                    MessageBox.Show("License Validation Successful!\n\nThe license is valid.", "Valid License", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    break;

                case LicenPro.Enums.LicenseStatus.Expired:
                    UpdateStatus("License has EXPIRED", Color.Orange);
                    pnlStatus.BackColor = Color.FromArgb(254, 243, 199);
                    MessageBox.Show("License Expired\n\nThe license has passed its expiration date.", "Expired License", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;

                case LicenPro.Enums.LicenseStatus.Invalid:
                    UpdateStatus("License is INVALID", Color.Red);
                    pnlStatus.BackColor = Color.FromArgb(254, 226, 226);
                    MessageBox.Show("License Invalid\n\nThe license file is invalid or credentials don't match.", "Invalid License", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    break;

                default:
                    UpdateStatus("Status: " + status.ToString(), Color.Red);
                    pnlStatus.BackColor = Color.FromArgb(254, 226, 226);
                    MessageBox.Show("License status: " + status.ToString(), "License Status", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;
            }
        }

        private void UpdateStatus(string message, Color color)
        {
            lblStatus.Text = message;
            lblStatus.ForeColor = color;
            lblValidationTime.Text = "Validated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private async void btnClear_Click(object? sender, EventArgs e)
        {
            // Disconnect session if connected
            if (LicenPro.SDK.SessionManager.IsConnected)
            {
                LicenPro.SDK.SessionManager.HeartbeatSent -= OnHeartbeatSent;
                LicenPro.SDK.SessionManager.SessionDisconnected -= OnSessionDisconnected;
                await LicenPro.SDK.SessionManager.DisconnectAsync();
            }

            // Optionally deactivate the device (uncomment if you want to deactivate on clear)
            // try
            // {
            //     await LicenPro.ActivationManager.DeactivateCurrentDeviceAsync();
            // }
            // catch { /* Ignore deactivation errors */ }

            txtLicenseFile.Text = "";
            txtPublicKey.Text = "";
            txtUserName.Text = "";
            txtLicenseKey.Text = "";
            lblStatus.Text = "Not Validated";
            lblStatus.ForeColor = Color.Gray;
            lblValidationTime.Text = "";
            pnlStatus.BackColor = Color.FromArgb(243, 244, 246);
        }

        /// <summary>
        /// Strips PEM headers/footers and whitespace from a key string, returning only the Base64 content.
        /// </summary>
        private string StripPemHeaders(string pemContent)
        {
            return pemContent
                .Replace("-----BEGIN PUBLIC KEY-----", "")
                .Replace("-----END PUBLIC KEY-----", "")
                .Replace("-----BEGIN RSA PUBLIC KEY-----", "")
                .Replace("-----END RSA PUBLIC KEY-----", "")
                .Replace("\r", "")
                .Replace("\n", "")
                .Replace(" ", "")
                .Trim();
        }

        /// <summary>
        /// Gets the public IP address of the current machine.
        /// </summary>
        private async Task<string> GetIPAddressAsync()
        {
            try
            {
                using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                var response = await httpClient.GetStringAsync("https://api.ipify.org");
                return response?.Trim() ?? "Unknown";
            }
            catch
            {
                return "Unknown";
            }
        }

        /// <summary>
        /// Activates the current device with full details including username and IP address.
        /// </summary>
        private async Task<bool> ActivateDeviceWithDetailsAsync(string licenseKey, string userName, string ipAddress)
        {
            try
            {
                var hardwareId = new LicenPro.Utilities.DefaultHardwareIdentifier().GetHardwareIdentifier();
                var deviceInfo = new
                {
                    LicenseKey = licenseKey,
                    HardwareId = hardwareId,
                    DeviceName = Environment.MachineName,
                    OperatingSystem = Environment.OSVersion.ToString(),
                    UserName = userName,  // Use license username, not Environment.UserName
                    IP = ipAddress  // Note: backend expects "IP" not "IpAddress"
                };

                var settings = new LicenPro.Models.Utils.SdkSettings
                {
                    ServerBaseEndpoint = "https://licenpro.runasp.net/api"
                };
                var endpoint = $"{settings.ServerBaseEndpoint}/activations";

                using var httpClient = new HttpClient();
                var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new StringContent(
                        System.Text.Json.JsonSerializer.Serialize(deviceInfo),
                        System.Text.Encoding.UTF8,
                        "application/json")
                };

                // Add API key header if available
                // Note: API key is optional for activation endpoint

                var response = await httpClient.SendAsync(request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Activation error: {ex.Message}", "Activation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
    }
}
