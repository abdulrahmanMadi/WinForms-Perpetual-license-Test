using System;
using System.Drawing;
using System.Windows.Forms;
using LicenPro.SDK;
using LicenPro.Utilities;

namespace WinFormsApp1
{
    public partial class Form1 : Form
    {
        private const string PagesEditFeatureName = "Pages Edit";
        private string _pagesEditFeatureKey = PagesEditFeatureName;
        private LicenseClient? _licenseClient;

        public Form1()
        {
            InitializeComponent();
            btnPagesEdit.Enabled = false;

            FormClosing += async (_, __) =>
            {
                try
                {
                    if (_licenseClient != null)
                        await _licenseClient.DisconnectAsync();
                }
                catch
                {
                    // ignore shutdown errors
                }
            };
        }

        // ───────────────────────────────────────────────────────────────
        //  Browse buttons (UI-only — kept in the desktop app)
        // ───────────────────────────────────────────────────────────────

        private void btnBrowseLicense_Click(object? sender, EventArgs e)
        {
            try
            {
                var dlg = new OpenFileDialog
                {
                    ShowHelp = true,
                    Filter = "LicenPro Binary License (*.bin)|*.bin|Legacy License Files (*.lic)|*.lic|All Files (*.*)|*.*",
                    Title = "Select LicenPro Binary License File (.bin)",
                    RestoreDirectory = true
                };
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    txtLicenseFile.Text = dlg.FileName;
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
                var dlg = new OpenFileDialog
                {
                    ShowHelp = true,
                    Filter = "Key Files (*.pem;*.key;*.txt)|*.pem;*.key;*.txt|All Files (*.*)|*.*",
                    Title = "Select Public Key File",
                    RestoreDirectory = true
                };
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    string content = System.IO.File.ReadAllText(dlg.FileName);
                    txtPublicKey.Text = StripPemHeaders(content);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ───────────────────────────────────────────────────────────────
        //  Validate — delegates everything to the SDK's LicenseClient
        // ───────────────────────────────────────────────────────────────

        private async void btnValidate_Click(object? sender, EventArgs e)
        {
            // Dispose previous client if any
            if (_licenseClient != null)
            {
                await _licenseClient.DisposeAsync();
                _licenseClient = null;
            }

            // Create the LicenseClient with the user's inputs
            _licenseClient = new LicenseClient(new LicenseClientOptions
            {
                LicenseFilePath    = txtLicenseFile.Text,
                PublicKey          = txtPublicKey.Text,
                UserName           = txtUserName.Text,
                LicenseKey         = txtLicenseKey.Text,
                ExpectedLicenseType = LicenPro.Enums.LicenseType.Perpetual
                // ServerEndpoint defaults to production; override if needed:
                // ServerEndpoint = "https://localhost:7138/api"
            });

            // Listen for session disconnected events
            _licenseClient.SessionDisconnected += (_, msg) =>
            {
                if (InvokeRequired)
                    Invoke(() => OnSessionDisconnected(msg));
                else
                    OnSessionDisconnected(msg);
            };

            // Run the full validation (the SDK handles everything)
            var result = await _licenseClient.ValidateAsync();

            if (result.IsValid)
            {
                // License is valid — update UI
                UpdateStatus("License is VALID!", Color.Green);
                pnlStatus.BackColor = Color.FromArgb(220, 252, 231);
                MessageBox.Show(
                    "License Validation Successful!\n\nThe license is valid.",
                    "Valid License",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                RefreshFeatureUi();
            }
            else
            {
                // Show the error from the SDK
                var icon = result.Status switch
                {
                    LicenseValidationStatus.DeviceBlocked => MessageBoxIcon.Stop,
                    LicenseValidationStatus.Expired       => MessageBoxIcon.Warning,
                    _                                     => MessageBoxIcon.Warning
                };

                MessageBox.Show(result.ErrorMessage, result.ErrorTitle, MessageBoxButtons.OK, icon);

                // Update status bar with appropriate color
                var (statusText, statusColor, panelColor) = result.Status switch
                {
                    LicenseValidationStatus.DeviceBlocked     => ("DEVICE BLOCKED", Color.DarkRed, Color.FromArgb(254, 202, 202)),
                    LicenseValidationStatus.Expired           => ("EXPIRED", Color.OrangeRed, Color.FromArgb(254, 226, 226)),
                    LicenseValidationStatus.CredentialsMismatch => ("Credentials don't match", Color.Orange, Color.FromArgb(254, 243, 199)),
                    LicenseValidationStatus.WrongLicenseType  => ($"Wrong type", Color.Orange, Color.FromArgb(254, 243, 199)),
                    LicenseValidationStatus.SignatureMismatch  => ("Wrong public key", Color.Red, Color.FromArgb(254, 226, 226)),
                    LicenseValidationStatus.InvalidFormat      => ("Invalid license format", Color.Red, Color.FromArgb(254, 226, 226)),
                    _                                         => ("Validation failed", Color.Red, Color.FromArgb(254, 226, 226))
                };
                UpdateStatus(statusText, statusColor);
                pnlStatus.BackColor = panelColor;
            }
        }

        // ───────────────────────────────────────────────────────────────
        //  Clear
        // ───────────────────────────────────────────────────────────────

        private async void btnClear_Click(object? sender, EventArgs e)
        {
            if (_licenseClient != null)
            {
                await _licenseClient.DisposeAsync();
                _licenseClient = null;
            }

            txtLicenseFile.Text = "";
            txtPublicKey.Text = "";
            txtUserName.Text = "";
            txtLicenseKey.Text = "";
            lblStatus.Text = "Not Validated";
            lblStatus.ForeColor = Color.Gray;
            lblValidationTime.Text = "";
            pnlStatus.BackColor = Color.FromArgb(243, 244, 246);
            btnPagesEdit.Enabled = false;
        }

        // ───────────────────────────────────────────────────────────────
        //  Feature management
        // ───────────────────────────────────────────────────────────────

        private void RefreshFeatureUi()
        {
            var all = FeatureManager.GetAllFeatures();
            if (all != null)
            {
                var exact = all.Keys.FirstOrDefault(k => string.Equals(k, PagesEditFeatureName, StringComparison.Ordinal));
                if (exact != null)
                    _pagesEditFeatureKey = exact;
                else
                {
                    var match = all.Keys.FirstOrDefault(k => string.Equals(k?.Trim(), PagesEditFeatureName, StringComparison.OrdinalIgnoreCase));
                    if (match != null) _pagesEditFeatureKey = match;
                }
            }

            btnPagesEdit.Enabled = FeatureManager.IsFeatureEnabled(_pagesEditFeatureKey);
        }

        private void btnPagesEdit_Click(object? sender, EventArgs e)
        {
            using var form = new PagesEditorForm(_pagesEditFeatureKey);
            form.ShowDialog(this);
            RefreshFeatureUi();
        }

        // ───────────────────────────────────────────────────────────────
        //  UI helpers
        // ───────────────────────────────────────────────────────────────

        private void UpdateStatus(string message, Color color)
        {
            lblStatus.Text = message;
            lblStatus.ForeColor = color;
            lblValidationTime.Text = "Validated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private void OnSessionDisconnected(string message)
        {
            UpdateStatus("Session Disconnected", Color.Orange);
            MessageBox.Show($"Session disconnected:\n{message}", "Session Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string StripPemHeaders(string pemContent)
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
    }
}
