using Microsoft.Extensions.Configuration;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddUserSecrets<Program>(optional: true)
    .Build();
    
var connectionString = config.GetConnectionString("LmsTrainingLab")
    ?? throw new InvalidOperationException("Missing connection string");
