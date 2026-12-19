using System.Globalization;
using SpaceWork.Core;

namespace SpaceWork.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        try
        {
            var path = Workspace.DefaultPath();
            var database = new Workspace(path);
            database.Initialize();

            while (true)
            {
                using var login = new LoginForm(database);
                if (login.ShowDialog() != DialogResult.OK)
                    return;

                if (login.Session.User.IsAdmin)
                    Ui.Run(() => login.Session.BackupForToday());

                using var main = new CatalogForm(login.Session);
                Application.Run(main);
                if (!main.SignOut)
                    return;
            }
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "СпейсВорк", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
