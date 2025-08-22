using System;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using System.Net;
using System.Text.Json;

public class PostProduct
{
    [Function("PostProduct")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "products")] HttpRequestData req)
    {
        var kv = Environment.GetEnvironmentVariable("KEY_VAULT_NAME") ?? "";
        var dbSecretName = Environment.GetEnvironmentVariable("DB_CONN_SECRET_NAME") ?? "SqlConnString";
        var apiSecretName = Environment.GetEnvironmentVariable("API_KEY_SECRET_NAME") ?? "ApiKey";

        var sc = new SecretClient(new Uri($"https://{kv}.vault.azure.net/"), new DefaultAzureCredential());
        var connString = (await sc.GetSecretAsync(dbSecretName)).Value.Value;
        var apiKey = (await sc.GetSecretAsync(apiSecretName)).Value.Value;

        if (!req.Headers.TryGetValues("x-api-key", out var values) || values.FirstOrDefault() != apiKey)
        {
            var unauthorized = req.CreateResponse(HttpStatusCode.Unauthorized);
            await unauthorized.WriteStringAsync("Missing or invalid x-api-key");
            return unauthorized;
        }

        using var sr = new StreamReader(req.Body);
        var body = await sr.ReadToEndAsync();
        var json = JsonDocument.Parse(body).RootElement;

        using (var conn = new SqlConnection(connString))
        {
            await conn.OpenAsync();
            using var cmd = new SqlCommand("INSERT INTO Products (Name, Description, Price, ImageUrl) VALUES (@n, @d, @p, @i)", conn);
            cmd.Parameters.AddWithValue("@n", json.GetProperty("name").GetString() ?? "");
            cmd.Parameters.AddWithValue("@d", json.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "");
            cmd.Parameters.AddWithValue("@p", json.GetProperty("price").GetDecimal());
            cmd.Parameters.AddWithValue("@i", json.TryGetProperty("imageUrl", out var i) ? i.GetString() ?? "" : "");
            await cmd.ExecuteNonQueryAsync();
        }

        var res = req.CreateResponse(HttpStatusCode.Created);
        await res.WriteStringAsync("{\"status\":\"inserted\"}");
        return res;
    }
}
