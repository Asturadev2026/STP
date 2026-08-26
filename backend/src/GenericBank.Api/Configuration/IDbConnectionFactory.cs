using System.Data;
using Npgsql;

namespace GenericBank.Api.Configuration;

public interface IDbConnectionFactory
{
    IDbConnection CreateConnection();
}

public class NpgsqlConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public NpgsqlConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new Exception("ConnectionStrings:Postgres is missing.");
    }

    public IDbConnection CreateConnection() => new NpgsqlConnection(_connectionString);
}
