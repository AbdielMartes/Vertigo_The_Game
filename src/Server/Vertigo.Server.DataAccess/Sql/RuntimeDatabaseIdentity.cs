using Microsoft.Extensions.Configuration;
using Vertigo.Server.CrossCutting.Configuration;

namespace Vertigo.Server.DataAccess.Sql;

internal sealed class RuntimeDatabaseIdentity
{

    public string Login { get; }

    public string Password { get; }
    private RuntimeDatabaseIdentity(string login, string password)
    {
        Login = login;
        Password = password;
    }

    public static RuntimeDatabaseIdentity Read(IConfiguration configuration)
    {
        const int SqlLoginLimit = 128;
        string? login = configuration["DatabaseSchema:RuntimeLogin"];
        string? password = configuration["DatabaseSchema:RuntimePassword"];
        if (string.IsNullOrWhiteSpace(login) || login.Length > SqlLoginLimit
            || string.Equals(login, "sa", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(password) || password.Length > SqlLoginLimit)
        {
            throw StartupConfigurationError.Create("Configure a dedicated runtime login and password for preparation.");
        }

        return new RuntimeDatabaseIdentity(login, password);
    }
}
