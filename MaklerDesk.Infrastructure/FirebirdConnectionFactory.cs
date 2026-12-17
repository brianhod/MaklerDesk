using FirebirdSql.Data.FirebirdClient;

public static class FirebirdConnectionFactory
{
    public static string DatabasePath =>
        Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "MaklerDesk",
            "Data",
            "maklerdesk.fdb"
        );

    public static string GetConnectionString()
    {
        return new FbConnectionStringBuilder
        {
            Database = DatabasePath,
            ClientLibrary = Path.Combine(
                AppContext.BaseDirectory,
                "Firebird",
                "fbclient.dll"
            ),
            UserID = "SYSDBA",
            ServerType = FbServerType.Embedded,
            Charset = "UTF8",
            Dialect = 3,
            Pooling = true
        }.ToString();
    }

    public static FbConnection CreateConnection()
    {
        return new FbConnection(GetConnectionString());
    }
}