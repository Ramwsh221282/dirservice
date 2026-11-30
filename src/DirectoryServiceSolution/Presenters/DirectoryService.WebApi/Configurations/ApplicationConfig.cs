using DirectoryService.Infrastructure.Identity.Configuration;
using Serilog;

public sealed class DatabaseConfig
{
    public const string HostNameKey = "DB_HOST";
    public const string PortKey = "DB_PORT";
    public const string UserNameKey = "DB_USERNAME";
    public const string PasswordKey = "DB_PASSWORD";
    public const string DatabaseNameKey = "DB_DATABASE";
    public string HostName { get; }
    public int Port { get; }
    public string UserName { get; }
    public string Password { get; }
    public string DatabaseName { get; }

    public DatabaseConfig(string hostName, int port, string userName, string password, string databaseName)
    {
        HostName = hostName;
        Port = port;
        UserName = userName;
        Password = password;
        DatabaseName = databaseName;
    }
}

public sealed class SeqConfig
{
    public const string HostKey = "SEQ_HOST";
    public string Host { get; }
    public SeqConfig(string host)
    {
        Host = host;
    }
}

public sealed class SeedConfig
{
    public const string Key = "USE_SEED";
    public bool UseSeed { get; }
    public SeedConfig(bool useSeed)
    {
        UseSeed = useSeed;
    }
}

public sealed class CorsConfig
{
    public const string AllowedOriginsKey = "CORS_ALLOWED_ORIGINS";
    public const string PolicyName = "ConfiguredCorsPolicy";

    public IReadOnlyList<string> AllowedOrigins { get; }

    public CorsConfig(IReadOnlyList<string> allowedOrigins)
    {
        AllowedOrigins = allowedOrigins;
    }

    public static CorsConfig FromRawValue(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return new CorsConfig([]);
        }

        string[] origins = rawValue
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(origin => origin.TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new CorsConfig(origins);
    }
}

public sealed class ApplicationConfig
{
    const int optionsCount = 5;
    const string error_suffix = "is not specified in environment variables";
    const string error_pattern = "{0} {1}";
    private DatabaseConfig? _database;
    private SeqConfig? _seq;
    private SeedConfig? _seed;
    private IdentityConfig? _identity;
    private CorsConfig? _cors;

    public DatabaseConfig Database
    {
        get
        {
            if (_database == null)
                throw new ApplicationException("Failed at config initialization");
            return _database;
        }
    }

    public SeqConfig Seq
    {
        get
        {
            if (_seq == null)
                throw new ApplicationException("Failed at config initialization");
            return _seq;
        }
    }

    public SeedConfig Seed
    {
        get
        {
            if (_seed == null)
                throw new ApplicationException("Failed at config initialization");
            return _seed;
        }
    }

    public IdentityConfig Identity
    {
        get
        {
            if (_identity == null)
                throw new ApplicationException("Failed at config initialization");
            return _identity;
        }
    }

    public CorsConfig Cors
    {
        get
        {
            if (_cors == null)
                throw new ApplicationException("Failed at config initialization");
            return _cors;
        }
    }

    /// <summary>
    /// Создаёт словарь с настройками приложения. 
    /// Настройки беруться из окружения или файла окружения `.env`.
    /// <param name="path">Путь к файлу `.env`, если используется файл `.env`.</param>
    /// </summary>
    private static Dictionary<string, string?> CreateEnvOptionsMap(string? path = null)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            return CreateConfigurationMap(path);
        }

        Dictionary<string, string?> map = new Dictionary<string, string?>(optionsCount);
        map[DatabaseConfig.DatabaseNameKey] = Environment.GetEnvironmentVariable(DatabaseConfig.DatabaseNameKey);
        map[DatabaseConfig.HostNameKey] = Environment.GetEnvironmentVariable(DatabaseConfig.HostNameKey);
        map[DatabaseConfig.PasswordKey] = Environment.GetEnvironmentVariable(DatabaseConfig.PasswordKey);
        map[DatabaseConfig.PortKey] = Environment.GetEnvironmentVariable(DatabaseConfig.PortKey);
        map[DatabaseConfig.UserNameKey] = Environment.GetEnvironmentVariable(DatabaseConfig.UserNameKey);

        map[SeedConfig.Key] = Environment.GetEnvironmentVariable(SeedConfig.Key);

        map[SeqConfig.HostKey] = Environment.GetEnvironmentVariable(SeqConfig.HostKey);

        map[CorsConfig.PolicyName] = Environment.GetEnvironmentVariable(CorsConfig.PolicyName);
        map[CorsConfig.AllowedOriginsKey] = Environment.GetEnvironmentVariable(CorsConfig.AllowedOriginsKey);

        map[IdentityConfig.JwtHashKeyKey] = Environment.GetEnvironmentVariable(IdentityConfig.JwtHashKeyKey);

        return map;
    }

    private static void LogErrors(Serilog.ILogger logger, Dictionary<string, string> errors)
    {
        bool hasErrors = errors.Count > 0;

        if (hasErrors)
        {
            foreach (string key in errors.Keys)
            {
                logger.Fatal("ERROR: {option}", errors[key]);
            }
            throw new ApplicationException(
                    "Failed at application configuration setup."
                );
        }
        else
        {
            logger.Information(
                "Configuration successfully loaded {count} options.",
                optionsCount
            );
        }
    }

    private static string FormatError(string pattern, params string[] keys)
    {
        return string.Format(pattern, keys);
    }

    private static void SetupApplicationConfigOptions(
        ApplicationConfig configuration,
        Dictionary<string, string?> options,
        Dictionary<string, string> errorsSource,
        Serilog.ILogger? logger = null)
    {
        options.TryGetValue(DatabaseConfig.HostNameKey, out string? db_hostName);
        options.TryGetValue(DatabaseConfig.PortKey, out string? db_port);
        options.TryGetValue(DatabaseConfig.UserNameKey, out string? db_userName);
        options.TryGetValue(DatabaseConfig.DatabaseNameKey, out string? db_name);
        options.TryGetValue(DatabaseConfig.PasswordKey, out string? db_password);
        options.TryGetValue(SeqConfig.HostKey, out string? seq_hostname);
        options.TryGetValue(SeedConfig.Key, out string? seed_useSeed);
        options.TryGetValue(IdentityConfig.JwtHashKeyKey, out string? identity_jwtHashKey);

        if (string.IsNullOrWhiteSpace(db_hostName))
        {
            errorsSource[DatabaseConfig.HostNameKey] = FormatError(
                error_pattern,
                DatabaseConfig.HostNameKey,
                error_suffix
            );
        }
        if (!int.TryParse(db_port ?? ReadOnlySpan<char>.Empty, out int db_port_parsed))
        {
            errorsSource[DatabaseConfig.PortKey] = FormatError(
                error_pattern,
                DatabaseConfig.PortKey,
                error_suffix
            );
        }
        if (string.IsNullOrWhiteSpace(db_userName))
        {
            errorsSource[DatabaseConfig.UserNameKey] = FormatError(
                error_pattern,
                DatabaseConfig.UserNameKey,
                error_suffix
            );
        }
        if (string.IsNullOrWhiteSpace(db_name))
        {
            errorsSource[DatabaseConfig.DatabaseNameKey] = FormatError(
                error_pattern,
                DatabaseConfig.DatabaseNameKey,
                error_suffix
            );
        }
        if (string.IsNullOrWhiteSpace(db_password))
        {
            errorsSource[DatabaseConfig.PasswordKey] = FormatError(
                error_pattern,
                DatabaseConfig.PasswordKey,
                error_suffix
            );
        }
        if (string.IsNullOrWhiteSpace(seq_hostname))
        {
            errorsSource[SeqConfig.HostKey] = FormatError(
                error_pattern,
                SeqConfig.HostKey,
                error_suffix
            );
        }
        else
        {
            configuration._seq = new SeqConfig(seq_hostname);
        }

        int seed_variant = -1;
        if (string.IsNullOrWhiteSpace(seed_useSeed))
        {
            errorsSource[SeedConfig.Key] = FormatError(
                error_pattern,
                SeedConfig.Key,
                error_suffix
            );
        }
        else
        {
            string lower = seed_useSeed.Trim().ToLower();
            switch (lower)
            {
                case "true":
                    seed_variant = 0;
                    break;
                case "false":
                    seed_variant = 1;
                    break;
                default:
                    break;
            }
        }
        if (seed_variant == -1)
        {
            errorsSource[SeedConfig.Key] =
                string.Format("Option: {0} should be either true or false.", SeedConfig.Key);
        }
        else
        {
            configuration._seed = new SeedConfig(seed_variant == 0 ? true : false);
        }

        if (string.IsNullOrWhiteSpace(identity_jwtHashKey))
        {
            errorsSource[IdentityConfig.JwtHashKeyKey] =
                FormatError(error_pattern, IdentityConfig.JwtHashKeyKey);
        }
        else
        {
            configuration._identity = new(identity_jwtHashKey);
        }

        if (logger != null)
        {
            LogErrors(logger, errorsSource);
        }


        configuration._cors = CorsConfig.FromRawValue(
            Environment.GetEnvironmentVariable(CorsConfig.AllowedOriginsKey)
        );

        if (
            !string.IsNullOrWhiteSpace(db_userName)
            && !string.IsNullOrWhiteSpace(db_hostName)
            && !string.IsNullOrWhiteSpace(db_userName)
            && !string.IsNullOrWhiteSpace(db_password)
            && !string.IsNullOrWhiteSpace(db_name))
        {
            configuration._database = new DatabaseConfig(
                db_hostName,
                db_port_parsed,
                db_userName,
                db_password,
                db_name
            );
        }
    }

    public static ApplicationConfig CreateFromEnvironment(string? path, ref Serilog.ILogger? logger)
    {
        ApplicationConfig config = new();
        Dictionary<string, string?> options = CreateEnvOptionsMap(path);
        Dictionary<string, string> errorClauses = new Dictionary<string, string>(optionsCount);
        SetupApplicationConfigOptions(config, options, errorClauses, logger);
        if (config._seq != null)
        {
            string host = config._seq.Host;
            logger = new LoggerConfiguration()
                .WriteTo.Console()
                .WriteTo.Debug()
                .WriteTo.Seq(host)
                .CreateLogger();
        }

        return config;
    }

    public static ApplicationConfig CreateForDevelopment(string? path, ref Serilog.ILogger? logger)
    {
        return File.Exists(path) ?
        CreateFromEnvFile(path, ref logger)
        : CreateFromEnvironment(path, ref logger);
    }

    public static ApplicationConfig CreateFromEnvFile(string path, ref Serilog.ILogger? logger)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ApplicationException(string.Format(".env file path is not specified. Specified: {0}", path));
        }

        ApplicationConfig config = new();
        Dictionary<string, string?> options = CreateEnvOptionsMap(path);
        Dictionary<string, string> errorClauses = new Dictionary<string, string>();
        SetupApplicationConfigOptions(config, options, errorClauses, logger);
        if (config._seq != null)
        {
            string host = config._seq.Host;
            logger = new LoggerConfiguration()
                .WriteTo.Console()
                .WriteTo.Debug()
                .WriteTo.Seq(host)
                .CreateLogger();
        }

        return config;
    }

    private static Dictionary<string, string?> CreateConfigurationMap(string path)
    {
        Dictionary<string, string?> configuration = new Dictionary<string, string?>();
        int linesRead = 1;

        if (path == ".env")
        {
            string bd = Path.Combine(AppContext.BaseDirectory, path);
            string cwd = Path.Combine(AppContext.BaseDirectory, path);

            if (File.Exists(bd))
            {
                path = bd;
            }

            if (File.Exists(cwd))
            {
                path = cwd;
            }
        }

        using (FileStream stream = new FileStream(path, FileMode.Open))
        {
            using (StreamReader reader = new StreamReader(stream))
            {
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    linesRead += 1;
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        throw new ApplicationException(string.Format(
                            ".env file: {0}. Invalid string at line: {1}",
                            path,
                            linesRead
                        ));
                    }

                    ReadOnlySpan<char> span = line.AsSpan();
                    int index = span.IndexOf('=');
                    if (index == -1)
                    {
                        throw new ApplicationException(string.Format(
                            ".env file: {0}. Invalid string at line: {1}",
                            path,
                            linesRead
                        ));
                    }

                    string key = span[0..index].ToString();
                    if (configuration.ContainsKey(key))
                    {
                        throw new ApplicationException(string.Format(
                            ".env file: {0}. Duplicate key at line: {1}",
                            path,
                            linesRead
                        ));
                    }

                    string value = span[(index + 1)..span.Length].ToString();
                    configuration[key] = value;
                }
            }
        }

        return configuration;
    }
}
