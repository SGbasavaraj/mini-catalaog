using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Threading.Tasks;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using System.Net;
using System.Text.Json;

public class GetProducts
{
    [Function("GetProducts")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "products")] HttpRequestData req)
    {
        var kv = Environment.GetEnvironmentVariable("KEY_VAULT_NAME") ?? "";
        var dbSecretName = Environment.GetEnvironmentVariable("DB_CONN_SECRET_NAME") ?? "SqlConnString";

        var sc = new SecretClient(new Uri($"https://{kv}.vault.azure.net/"), new DefaultAzureCredential());
        var connString = (await sc.GetSecretAsync(dbSecretName)).Value.Value;

        var list = new List<Dictionary<string, object>>();

        using (var conn = new SqlConnection(connString))
        {
            await conn.OpenAsync();
            using var cmd = new SqlCommand("SELECT ProductID, Name, Description, Price, ImageUrl FROM Products", conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var row = new Dictionary<string, object>
                {
                    ["ProductID"] = reader["ProductID"],
                    ["Name"] = reader["Name"],
                    ["Description"] = reader["Description"],
                    ["Price"] = reader["Price"],
                    ["ImageUrl"] = reader["ImageUrl"]
                };
                list.Add(row);
            }
        }

        var res = req.CreateResponse(HttpStatusCode.OK);
        await res.WriteStringAsync(JsonSerializer.Serialize(list));
        return res;
    }
}
