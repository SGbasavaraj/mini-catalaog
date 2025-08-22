using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using System.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(p => p.AddDefaultPolicy(b => b.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();

string kv = Environment.GetEnvironmentVariable("KEY_VAULT_NAME") ?? "";
string dbSecret = Environment.GetEnvironmentVariable("DB_CONN_SECRET_NAME") ?? "SqlConnString";
string apiSecret = Environment.GetEnvironmentVariable("API_KEY_SECRET_NAME") ?? "ApiKey";

var secretClient = new SecretClient(new Uri($"https://{kv}.vault.azure.net/"), new DefaultAzureCredential());
string connString = secretClient.GetSecret(dbSecret).Value.Value;
string apiKey = secretClient.GetSecret(apiSecret).Value.Value;

app.MapGet("/products", async () => {
    var list = new List<Dictionary<string,object>>();
    using var conn = new SqlConnection(connString);
    await conn.OpenAsync();
    using var cmd = new SqlCommand("SELECT ProductID,Name,Description,Price,ImageUrl FROM Products", conn);
    using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync()) {
        var row = new Dictionary<string,object> {
            ["ProductID"]=reader["ProductID"],
            ["Name"]=reader["Name"],
            ["Description"]=reader["Description"],
            ["Price"]=reader["Price"],
            ["ImageUrl"]=reader["ImageUrl"]
        };
        list.Add(row);
    }
    return Results.Ok(list);
});

app.MapPost("/products", async (HttpRequest req) => {
    if (!req.Headers.TryGetValue("x-api-key", out var h) || h.ToString() != apiKey) return Results.Unauthorized();
    using var sr = new StreamReader(req.Body);
    var body = await sr.ReadToEndAsync();
    var json = System.Text.Json.JsonDocument.Parse(body).RootElement;
    using var conn = new SqlConnection(connString);
    await conn.OpenAsync();
    using var cmd = new SqlCommand("INSERT INTO Products (Name,Description,Price,ImageUrl) VALUES (@n,@d,@p,@i)", conn);
    cmd.Parameters.AddWithValue("@n", json.GetProperty("name").GetString() ?? "");
    cmd.Parameters.AddWithValue("@d", json.GetProperty("description").GetString() ?? "");
    cmd.Parameters.AddWithValue("@p", json.GetProperty("price").GetDecimal());
    cmd.Parameters.AddWithValue("@i", json.GetProperty("imageUrl").GetString() ?? "");
    await cmd.ExecuteNonQueryAsync();
    return Results.Created("/products", new { status="inserted" });
});

app.Run();
