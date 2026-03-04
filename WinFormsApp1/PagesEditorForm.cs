using System;
using System.Drawing;
using System.Windows.Forms;
using LicenPro.Exceptions;
using LicenPro.SDK;

namespace WinFormsApp1
{
    public sealed class PagesEditorForm : Form
    {
        private readonly string _featureKey;
        private readonly RichTextBox _editor;
        private readonly Button _btnSave;
        private readonly Label _lblTitle;

        public PagesEditorForm(string featureKey)
        {
            _featureKey = featureKey;

            Text = "Pages Editor";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(640, 420);

            _lblTitle = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.FromArgb(31, 41, 55),
                Location = new Point(16, 16),
                Text = "Pages Edit"
            };

            _editor = new RichTextBox
            {
                Location = new Point(16, 56),
                Size = new Size(608, 300),
                Font = new Font("Segoe UI", 10F),
                Text = "Try editing this text. Save should only be available when the feature is licensed."
            };

            _btnSave = new Button
            {
                Location = new Point(16, 372),
                Size = new Size(180, 32),
                Text = "Save",
                BackColor = Color.FromArgb(34, 197, 94),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnSave.FlatAppearance.BorderSize = 0;
            _btnSave.Click += OnSaveClick;

            Controls.Add(_lblTitle);
            Controls.Add(_editor);
            Controls.Add(_btnSave);

            Shown += OnShown;
        }

        private void OnShown(object? sender, EventArgs e)
        {
            try
            {
                FeatureManager.ThrowIfNotAllowed(_featureKey, trackUsage: true);
                _btnSave.Enabled = true;
                _editor.ReadOnly = false;
            }
            catch (FeatureNotLicensedException ex)
            {
                _btnSave.Enabled = false;
                _editor.ReadOnly = true;
                MessageBox.Show(ex.Message, "Not Allowed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
            }
        }

        private void OnSaveClick(object? sender, EventArgs e)
        {
            FeatureManager.TrackFeatureUsage(_featureKey, new() { ["action"] = "save" });
            MessageBox.Show("Saved (demo).", "Pages Edit", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}

