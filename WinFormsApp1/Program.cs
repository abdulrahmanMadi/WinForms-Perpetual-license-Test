namespace WinFormsApp1
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            try
            {
                // No SDK initialization needed here — LicenseClient handles it all.
                ApplicationConfiguration.Initialize();
                Application.Run(new Form1());
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Startup Error:\n\n{ex.Message}\n\n{ex.StackTrace}",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
