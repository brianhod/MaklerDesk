using FirebirdSql.Data.FirebirdClient;

public static class FirebirdDatabaseInitializer
{
    public static void Initialize()
    {
        var databasePath =
            FirebirdConnectionFactory.DatabasePath;

        Directory.CreateDirectory(
            Path.GetDirectoryName(databasePath)!
        );

        if (!File.Exists(databasePath))
        {
            FbConnection.CreateDatabase(
                FirebirdConnectionFactory.GetConnectionString(),
                pageSize: 16384,
                forcedWrites: true,
                overwrite: false
            );
        }
    }
}