using Oracle.ManagedDataAccess.Client;
using System.Data;
using U360Prospect.Models;
using U360Prospect.Data;

namespace U360Prospect.Repositories;

public class ProspectRepository
{
    private readonly OracleConnectionFactory _connectionFactory;

public ProspectRepository(
    OracleConnectionFactory connectionFactory)
{
    _connectionFactory = connectionFactory;
}


    // =========================================================
    // GET ALL PROSPECTS
    // =========================================================
    public async Task<PagedResult<Prospect>> GetAllAsync(
        string? searchTerm = null,
        string? country = null,
        string? region = null,
        string? prospectType = null,
        string? ubaCustomer = null,
	string? industry = null,
        int pageNumber = 1,
        int pageSize = 20,
        string sortColumn = "ProspectName",
        string sortDirection = "asc",
	string assignedCountryCode = "",
        bool isAdmin = false
	)
    {
        var results = new PagedResult<Prospect>
        {
            PageNumber = pageNumber,
            PageSize = pageSize
        };

        var whereConditions = new List<string>();
        var parameters = new List<OracleParameter>();


	// =====================================================
// SECURITY: ASSIGNED COUNTRY SCOPE
// =====================================================
whereConditions.Add("""
    (
        :IsAdmin = 1
        OR UPPER(TRIM(COUNTRY)) = :AssignedCountryCode
    )
    """);

parameters.Add(
    new OracleParameter(
        ":IsAdmin",
        OracleDbType.Int32)
    {
        Value = isAdmin ? 1 : 0
    });

parameters.Add(
    new OracleParameter(
        ":AssignedCountryCode",
        OracleDbType.Varchar2)
    {
        Value = assignedCountryCode.Trim().ToUpperInvariant()
    });

        // =====================================================
        // SEARCH
        // =====================================================
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            whereConditions.Add("""
                (
                    LOWER(COMPANY_NAME) LIKE LOWER(:SearchTerm)
                    OR LOWER(PROSPECT_NAME) LIKE LOWER(:SearchTerm)
                    OR LOWER(PROSPECT_TYPE) LIKE LOWER(:SearchTerm)
                    OR LOWER(INDUSTRY) LIKE LOWER(:SearchTerm)
                    OR LOWER(COUNTRY) LIKE LOWER(:SearchTerm)
                    OR LOWER(REGION) LIKE LOWER(:SearchTerm)
                )
                """);

            parameters.Add(
                new OracleParameter(
                    ":SearchTerm",
                    OracleDbType.Varchar2)
                {
                    Value = $"%{searchTerm.Trim()}%"
                });
        }


        // =====================================================
        // COUNTRY FILTER
        // =====================================================
        if (!string.IsNullOrWhiteSpace(country))
        {
            whereConditions.Add(
                "LOWER(COUNTRY) = LOWER(:Country)");

            parameters.Add(
                new OracleParameter(
                    ":Country",
                    OracleDbType.Varchar2)
                {
                    Value = country.Trim()
                });
        }

	// =====================================================
// INDUSTRY FILTER
// =====================================================
if (!string.IsNullOrWhiteSpace(industry))
{
    whereConditions.Add(
        "LOWER(INDUSTRY) = LOWER(:Industry)");

    parameters.Add(
        new OracleParameter(
            ":Industry",
            OracleDbType.Varchar2)
        {
            Value = industry.Trim()
        });
}


        // =====================================================
        // REGION FILTER
        // =====================================================
        if (!string.IsNullOrWhiteSpace(region))
        {
            whereConditions.Add(
                "LOWER(REGION) = LOWER(:Region)");

            parameters.Add(
                new OracleParameter(
                    ":Region",
                    OracleDbType.Varchar2)
                {
                    Value = region.Trim()
                });
        }


        // =====================================================
        // PROSPECT TYPE FILTER
        // =====================================================
        if (!string.IsNullOrWhiteSpace(prospectType))
        {
            whereConditions.Add(
                "LOWER(PROSPECT_TYPE) = LOWER(:ProspectType)");

            parameters.Add(
                new OracleParameter(
                    ":ProspectType",
                    OracleDbType.Varchar2)
                {
                    Value = prospectType.Trim()
                });
        }


        // =====================================================
        // UBA CUSTOMER FILTER
        // =====================================================
        if (!string.IsNullOrWhiteSpace(ubaCustomer))
        {
            whereConditions.Add(
                "LOWER(UBA_CUSTOMER) = LOWER(:UbaCustomer)");

            parameters.Add(
                new OracleParameter(
                    ":UbaCustomer",
                    OracleDbType.Varchar2)
                {
                    Value = ubaCustomer.Trim()
                });
        }


        var whereClause =
            whereConditions.Count > 0
                ? "WHERE " + string.Join(" AND ", whereConditions)
                : "";


        // =====================================================
        // SAFE SORTING
        // =====================================================
        var allowedSortColumns =
            new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase)
            {
                ["CompanyName"] = "COMPANY_NAME",
                ["ProspectName"] = "PROSPECT_NAME",
                ["ProspectType"] = "PROSPECT_TYPE",
                ["Industry"] = "INDUSTRY",
                ["Country"] = "COUNTRY",
                ["Region"] = "REGION",
                ["State"] = "STATE",
                ["UbaCustomer"] = "UBA_CUSTOMER"
            };

        var orderColumn =
            allowedSortColumns.TryGetValue(
                sortColumn,
                out var mappedColumn)
                ? mappedColumn
                : "PROSPECT_NAME";

        var orderDirection =
            sortDirection.Equals(
                "desc",
                StringComparison.OrdinalIgnoreCase)
                ? "DESC"
                : "ASC";


        // =====================================================
        // COUNT
        // =====================================================
        var countSql = $"""
            SELECT COUNT(*)
            FROM U360PROSPECT.PROSPECT
            {whereClause}
            """;


        await using (var connection =
            _connectionFactory.CreateConnection())
        {
            await connection.OpenAsync();

            await using var countCommand =
                new OracleCommand(countSql, connection);

            countCommand.BindByName = true;

            foreach (var parameter in parameters)
            {
                countCommand.Parameters.Add(
                    new OracleParameter(
                        parameter.ParameterName,
                        parameter.OracleDbType)
                    {
                        Value = parameter.Value
                    });
            }

            results.TotalCount =
                Convert.ToInt32(
                    await countCommand.ExecuteScalarAsync());
        }


        if (results.TotalCount == 0)
        {
            results.Items = new List<Prospect>();
            return results;
        }


        if (pageNumber < 1)
            pageNumber = 1;

        if (pageNumber > results.TotalPages)
            pageNumber = results.TotalPages;

        results.PageNumber = pageNumber;


        var offset =
            (pageNumber - 1) * pageSize;


        // =====================================================
        // SELECT
        // =====================================================
        var sql = $"""
            SELECT
                PROSPECT_ID,
                COUNTRY,
                COMPANY_NAME,
                PROSPECT_NAME,
                CONTACT_PERSON,
                CONTACT_PERSON,
                PROSPECT_TYPE,
                FUNDED,
                ADDRESS,
                STATE,
                REGION,
                PHONE,
                EMAIL,
                INDUSTRY,
                UBA_CUSTOMER,
                MARKETED_BY,
                MARKETED_DATE,
                BRANCH_ID,
                ACQUISITION_STATUS,
                UPLOADED_DATE,
                CONVERTED_DATE,
                REMARKS
            FROM U360PROSPECT.PROSPECT
            {whereClause}
            ORDER BY {orderColumn} {orderDirection}
            OFFSET :Offset ROWS
            FETCH NEXT :PageSize ROWS ONLY
            """;


        await using (var connection =
            _connectionFactory.CreateConnection())
        {
            await connection.OpenAsync();

            await using var command =
                new OracleCommand(sql, connection);

            command.BindByName = true;

            foreach (var parameter in parameters)
            {
                command.Parameters.Add(
                    new OracleParameter(
                        parameter.ParameterName,
                        parameter.OracleDbType)
                    {
                        Value = parameter.Value
                    });
            }

            command.Parameters.Add(
                new OracleParameter(
                    ":Offset",
                    OracleDbType.Int32)
                {
                    Value = offset
                });

            command.Parameters.Add(
                new OracleParameter(
                    ":PageSize",
                    OracleDbType.Int32)
                {
                    Value = pageSize
                });


            await using var reader =
                await command.ExecuteReaderAsync();

            var items = new List<Prospect>();

            while (await reader.ReadAsync())
            {
                items.Add(MapProspect(reader));
            }

            results.Items = items;
        }


        return results;
    }


    // =========================================================
    // GET COUNTRIES
    // =========================================================
public Task<List<string>> GetCountriesAsync()
{
    var countries = CountryCatalog.All
        .Select(country => country.Code)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(code => code, StringComparer.OrdinalIgnoreCase)
        .ToList();

    return Task.FromResult(countries);
}

    // =========================================================
    // GET REGIONS
    // =========================================================
    public async Task<List<string>> GetRegionsAsync(
        string? country = null)
    {
        var conditions = new List<string>
        {
            "REGION IS NOT NULL",
            "TRIM(REGION) IS NOT NULL"
        };

        var parameters = new List<OracleParameter>();

        if (!string.IsNullOrWhiteSpace(country))
        {
            conditions.Add(
                "UPPER(TRIM(COUNTRY)) = UPPER(TRIM(:Country))");

            parameters.Add(
                new OracleParameter(
                    ":Country",
                    OracleDbType.Varchar2)
                {
                    Value = country.Trim()
                });
        }

        var sql = $"""
            SELECT DISTINCT REGION
            FROM U360PROSPECT.PROSPECT
            WHERE {string.Join(" AND ", conditions)}
            ORDER BY REGION
            """;

        var regions = new List<string>();

        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync();

        await using var command =
            new OracleCommand(sql, connection);

        command.BindByName = true;

        foreach (var parameter in parameters)
        {
            command.Parameters.Add(parameter);
        }

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            regions.Add(reader.GetString(0));
        }

        return regions;
    }


public async Task<List<string>> GetBranchesAsync(
    string? country = null,
    string? region = null)
{
    var whereConditions = new List<string>();
    var parameters = new List<OracleParameter>();

    if (!string.IsNullOrWhiteSpace(country))
    {
        whereConditions.Add(
            "UPPER(TRIM(COUNTRY)) = UPPER(TRIM(:Country))");

        parameters.Add(
            new OracleParameter(
                ":Country",
                OracleDbType.Varchar2)
            {
                Value = country.Trim()
            });
    }

    if (!string.IsNullOrWhiteSpace(region))
    {
        whereConditions.Add(
            "LOWER(REGION) = LOWER(:Region)");

        parameters.Add(
            new OracleParameter(
                ":Region",
                OracleDbType.Varchar2)
            {
                Value = region.Trim()
            });
    }

    whereConditions.Add(
        "BRANCH_ID IS NOT NULL");

    whereConditions.Add(
        "TRIM(BRANCH_ID) IS NOT NULL");

    var whereClause =
        "WHERE " +
        string.Join(
            " AND ",
            whereConditions);

    var sql = $"""
        SELECT DISTINCT TRIM(BRANCH_ID) AS BRANCH_ID
        FROM U360PROSPECT.PROSPECT
        {whereClause}
        ORDER BY TRIM(BRANCH_ID)
        """;

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    foreach (var parameter in parameters)
    {
        command.Parameters.Add(parameter);
    }

    var branches = new List<string>();

    await using var reader =
        await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        if (!reader.IsDBNull(0))
        {
            branches.Add(
                reader.GetString(0).Trim());
        }
    }

    return branches;
}

    // =========================================================
    // GET PROSPECT TYPES
    // =========================================================
    public async Task<List<string>> GetProspectTypesAsync()
    {
        const string sql = """
            SELECT DISTINCT PROSPECT_TYPE
            FROM U360PROSPECT.PROSPECT
            WHERE PROSPECT_TYPE IS NOT NULL
              AND TRIM(PROSPECT_TYPE) IS NOT NULL
            ORDER BY PROSPECT_TYPE
            """;

        var prospectTypes = new List<string>();

        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync();

        await using var command =
            new OracleCommand(sql, connection);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            prospectTypes.Add(reader.GetString(0));
        }

        return prospectTypes;
    }

    // =========================================================
// GET INDUSTRIES
// =========================================================
public async Task<List<string>> GetIndustriesAsync()
{
    const string sql = """
        SELECT DISTINCT INDUSTRY
        FROM U360PROSPECT.PROSPECT
        WHERE INDUSTRY IS NOT NULL
          AND TRIM(INDUSTRY) IS NOT NULL
        ORDER BY INDUSTRY
        """;

    var industries = new List<string>();

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    await using var reader =
        await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        industries.Add(reader.GetString(0));
    }

    return industries;
}


    // =========================================================
    // GET BY PROSPECT ID
    // =========================================================
    public async Task<Prospect?> GetByIdAsync(
    string id,
    string assignedCountryCode = "",
    bool isAdmin = false)
    {
        const string sql = """
            SELECT
                PROSPECT_ID,
                COUNTRY,
                COMPANY_NAME,
                PROSPECT_NAME,
                CONTACT_PERSON,
                PROSPECT_TYPE,
                FUNDED,
                ADDRESS,
                STATE,
                REGION,
                PHONE,
                EMAIL,
                INDUSTRY,
                UBA_CUSTOMER,
                MARKETED_BY,
                MARKETED_DATE,
                BRANCH_ID,
                ACQUISITION_STATUS,
                UPLOADED_DATE,
                CONVERTED_DATE,
                REMARKS
            FROM U360PROSPECT.PROSPECT
            WHERE PROSPECT_ID = TO_NUMBER(:Id)
            AND (
            :IsAdmin = 1
            OR UPPER(TRIM(COUNTRY)) = :AssignedCountryCode)
            """;

        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync();

        await using var command =
            new OracleCommand(sql, connection);

        command.BindByName = true;

        command.Parameters.Add(
            new OracleParameter(
                ":Id",
                OracleDbType.Varchar2)
            {
                Value = id
            });

	command.Parameters.Add(
    new OracleParameter(
        ":IsAdmin",
        OracleDbType.Int32)
    {
        Value = isAdmin ? 1 : 0
    });

command.Parameters.Add(
    new OracleParameter(
        ":AssignedCountryCode",
        OracleDbType.Varchar2)
    {
        Value = assignedCountryCode.Trim().ToUpperInvariant()
    });

        await using var reader =
            await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            return MapProspect(reader);
        }

        return null;
    }


    // =========================================================
    // INSERT
    // =========================================================
    // =========================================================
// INSERT
// =========================================================
public async Task AddAsync(Prospect prospect)
{
    const string sql = """
        INSERT INTO U360PROSPECT.PROSPECT
        (
            COUNTRY,
            COMPANY_NAME,
            PROSPECT_NAME,
            CONTACT_PERSON,
            PROSPECT_TYPE,
            FUNDED,
            ADDRESS,
            STATE,
            REGION,
            PHONE,
            EMAIL,
            INDUSTRY,
            UBA_CUSTOMER,
            MARKETED_BY,
            MARKETED_DATE,
            BRANCH_ID,
            ACQUISITION_STATUS,
            UPLOADED_DATE,
            CONVERTED_DATE,
            REMARKS
        )
        VALUES
        (
            :Country,
            :CompanyName,
            :ProspectName,
            :contactperson,
            :ProspectType,
            :Funded,
            :Address,
            :State,
            :Region,
            :Phone,
            :Email,
            :Industry,
            :UbaCustomer,
            :MarketedBy,
            :MarketedDate,
            :BranchId,
            :AcquisitionStatus,
             SYSDATE,
            NULL,
            :Remarks
        )
        """;

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    AddStringParameter(
        command,
        ":Country",
        prospect.Country);

    AddStringParameter(
        command,
        ":CompanyName",
        prospect.CompanyName);

    AddStringParameter(
        command,
        ":ProspectName",
        prospect.ProspectName);

    AddStringParameter(
        command,
        ":ContactPerson",
	 prospect.ContactPerson);

    AddStringParameter(
        command,
        ":ProspectType",
        prospect.ProspectType);

    AddStringParameter(
    command,
    ":Funded",
    prospect.Funded);

    AddStringParameter(
        command,
        ":Address",
        prospect.Address);

    AddStringParameter(
        command,
        ":State",
        prospect.State);

    AddStringParameter(
        command,
        ":Region",
        prospect.Region);

    AddStringParameter(
        command,
        ":Phone",
        prospect.Phone);

    AddStringParameter(
        command,
        ":Email",
        prospect.Email);

    AddStringParameter(
        command,
        ":Industry",
        prospect.Industry);

    AddStringParameter(command,
        ":BranchId",
        prospect.BranchId);

    // New prospects always start as non-customers.
    AddStringParameter(
        command,
        ":UbaCustomer",
        "No");

    AddStringParameter(
        command,
        ":MarketedBy",
        prospect.MarketedBy);

    if (prospect.MarketedDate.HasValue)
    {
        command.Parameters.Add(
            new OracleParameter(
                ":MarketedDate",
                OracleDbType.Date)
            {
                Value = prospect.MarketedDate.Value
            });
    }
    else
    {
        command.Parameters.Add(
            new OracleParameter(
                ":MarketedDate",
                OracleDbType.Date)
            {
                Value = DBNull.Value
            });
    }

    AddStringParameter(
        command,
        ":AcquisitionStatus",
        prospect.AcquisitionStatus ?? "New");

    AddStringParameter(
        command,
        ":Remarks",
        prospect.Remarks);

    await command.ExecuteNonQueryAsync();
}



public async Task<(int Inserted, int Skipped)> BulkAddAsync(
    IReadOnlyCollection<Prospect> prospects)
{
    if (prospects.Count == 0)
        return (0, 0);

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    // Load existing duplicate keys once.
    var existingKeys =
        new HashSet<(string Country, string Company,
                      string Prospect, string Branch)>();

    const string existingSql = """
        SELECT COUNTRY, COMPANY_NAME, PROSPECT_NAME, BRANCH_ID
        FROM U360PROSPECT.PROSPECT
        """;

    await using (var existingCommand =
        new OracleCommand(existingSql, connection))
    await using (var reader =
        await existingCommand.ExecuteReaderAsync())
    {
        while (await reader.ReadAsync())
        {
            existingKeys.Add((
                NormalizeKeyPart(reader.GetValue(0)),
                NormalizeKeyPart(reader.GetValue(1)),
                NormalizeKeyPart(reader.GetValue(2)),
                NormalizeKeyPart(reader.GetValue(3))
            ));
        }
    }

    var pending = new List<Prospect>();
    int skipped = 0;

    // Detect duplicates both in Oracle and within this workbook.
    foreach (var prospect in prospects)
    {
        var key = (
            NormalizeKeyPart(prospect.Country),
            NormalizeKeyPart(prospect.CompanyName),
            NormalizeKeyPart(prospect.ProspectName),
            NormalizeKeyPart(prospect.BranchId)
        );

        if (!existingKeys.Add(key))
        {
            skipped++;
            continue;
        }

        pending.Add(prospect);
    }

    if (pending.Count == 0)
        return (0, skipped);

    const string insertSql = """
        INSERT INTO U360PROSPECT.PROSPECT
        (
            COUNTRY,
            COMPANY_NAME,
            PROSPECT_NAME,
            CONTACT_PERSON,
            PROSPECT_TYPE,
            FUNDED,
            ADDRESS,
            STATE,
            REGION,
            PHONE,
            EMAIL,
            INDUSTRY,
            UBA_CUSTOMER,
            MARKETED_BY,
            MARKETED_DATE,
            BRANCH_ID,
            ACQUISITION_STATUS,
            UPLOADED_DATE,
            CONVERTED_DATE,
            REMARKS
        )
        VALUES
        (
            :Country,
            :CompanyName,
            :ProspectName,
            :ContactPerson,
            :ProspectType,
            :Funded,
            :Address,
            :State,
            :Region,
            :Phone,
            :Email,
            :Industry,
            'No',
            :MarketedBy,
            :MarketedDate,
            :BranchId,
            :AcquisitionStatus,
            SYSDATE,
            NULL,
            :Remarks
        )
        """;

    using var transaction = connection.BeginTransaction();

    try
    {
        const int batchSize = 500;

        for (int start = 0; start < pending.Count; start += batchSize)
        {
            var batch = pending
                .Skip(start)
                .Take(batchSize)
                .ToArray();

            await using var command =
                new OracleCommand(insertSql, connection)
                {
                    BindByName = true,
                    ArrayBindCount = batch.Length,
                    Transaction = transaction
                };

            void AddStringArray(
                string name,
                Func<Prospect, string?> selector)
            {
                var values = batch
                    .Select(p => selector(p) ?? string.Empty)
                    .ToArray();

                var parameter = command.Parameters.Add(
                    name, OracleDbType.Varchar2);

                parameter.Value = values;

                parameter.ArrayBindSize = values
                    .Select(v => Math.Max(
                        1,
                        System.Text.Encoding.UTF8.GetByteCount(v)))
                    .ToArray();
            }

            AddStringArray("Country", p => p.Country);
            AddStringArray("CompanyName", p => p.CompanyName);
            AddStringArray("ProspectName", p => p.ProspectName);
            AddStringArray("ContactPerson", p => p.ContactPerson);
            AddStringArray("ProspectType", p => p.ProspectType);
            AddStringArray("Address", p => p.Address);
            AddStringArray("State", p => p.State);
            AddStringArray("Region", p => p.Region);
            AddStringArray("Phone", p => p.Phone);
            AddStringArray("Email", p => p.Email);
            AddStringArray("Industry", p => p.Industry);
	    AddStringArray("Funded", p => p.Funded);
            AddStringArray("MarketedBy", p => p.MarketedBy);
            AddStringArray("BranchId", p => p.BranchId);
            AddStringArray(
                "AcquisitionStatus",
                p => p.AcquisitionStatus ?? "New");
            AddStringArray("Remarks", p => p.Remarks);

            var marketedDate = command.Parameters.Add(
                "MarketedDate", OracleDbType.Date);

            marketedDate.Value = batch
                .Select(p => p.MarketedDate.HasValue
                    ? (object)p.MarketedDate.Value
                    : DBNull.Value)
                .ToArray();

            await command.ExecuteNonQueryAsync();
        }

        transaction.Commit();
    }
    catch
    {
        try
        {
            transaction.Rollback();
        }
        catch
        {
            // Preserve the original database error.
        }

        throw;
    }

    return (pending.Count, skipped);
}

private static string NormalizeKeyPart(object? value)
{
    return (Convert.ToString(value)?.Trim() ?? string.Empty)
        .ToUpperInvariant();
}



public async Task<long> CreateUploadBatchAsync(
    string fileName,
    string uploadedBy,
    int totalRows)
{
    const string sql = """
        INSERT INTO U360PROSPECT.PROSPECT_UPLOAD_BATCH
        (
            FILE_NAME,
            UPLOADED_BY,
            TOTAL_ROWS,
            BATCH_STATUS
        )
        VALUES
        (
            :FileName,
            :UploadedBy,
            :TotalRows,
            'UPLOADED'
        )
        RETURNING BATCH_ID INTO :BatchId
        """;

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    command.Parameters.Add(
        "FileName",
        OracleDbType.Varchar2,
        255).Value = Path.GetFileName(fileName);

    command.Parameters.Add(
        "UploadedBy",
        OracleDbType.Varchar2,
        1024).Value = uploadedBy;

    command.Parameters.Add(
        "TotalRows",
        OracleDbType.Int32).Value = totalRows;

    var batchIdParameter = command.Parameters.Add(
        "BatchId",
        OracleDbType.Decimal);

    batchIdParameter.Direction = ParameterDirection.Output;

    await command.ExecuteNonQueryAsync();

    return Convert.ToInt64(batchIdParameter.Value.ToString());
}


public async Task<List<ProspectUploadBatch>> GetUploadBatchesAsync()
{
    const string sql = """
        SELECT
            BATCH_ID,
            FILE_NAME,
            UPLOADED_BY,
            UPLOAD_DATE,
            TOTAL_ROWS,
            VALID_ROWS,
            EXISTING_ROWS,
            ERROR_ROWS,
            BATCH_STATUS
        FROM U360PROSPECT.PROSPECT_UPLOAD_BATCH
        ORDER BY UPLOAD_DATE DESC
        FETCH FIRST 2 ROWS ONLY
        """;

    var batches = new List<ProspectUploadBatch>();

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    await using var reader =
        await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        batches.Add(new ProspectUploadBatch
        {
            BatchId = Convert.ToInt64(reader["BATCH_ID"]),
            FileName = reader["FILE_NAME"]?.ToString() ?? "",
            UploadedBy = reader["UPLOADED_BY"]?.ToString() ?? "",
            UploadDate = Convert.ToDateTime(reader["UPLOAD_DATE"]),
            TotalRows = Convert.ToInt32(reader["TOTAL_ROWS"]),
            ValidRows = Convert.ToInt32(reader["VALID_ROWS"]),
            ExistingRows = Convert.ToInt32(reader["EXISTING_ROWS"]),
            ErrorRows = Convert.ToInt32(reader["ERROR_ROWS"]),
            BatchStatus = reader["BATCH_STATUS"]?.ToString() ?? ""
        });
    }

    return batches;
}


public async Task<int> InsertUploadStageRowsAsync(
    long batchId,
    IReadOnlyCollection<ProspectUploadStage> rows)
{
    if (rows.Count == 0)
        return 0;

const string sql = """
    INSERT INTO U360PROSPECT.PROSPECT_UPLOAD_STAGE
    (
        BATCH_ID,
        COMPANY_NAME,
        PROSPECT_NAME,
        PROSPECT_TYPE,
        CONTACT_PERSON,
        ADDRESS,
        STATE,
        REGION,
        PHONE,
        EMAIL,
        INDUSTRY,
        COUNTRY,
        REMARKS,
        BRANCH_ID,
        FUNDED,
        MARKETED_BY,
        MARKETED_DATE,
        ACQUISITION_STATUS,
        VALIDATION_STATUS
    )
    VALUES
    (
        :BatchId,
        :CompanyName,
        :ProspectName,
        :ProspectType,
        :ContactPerson,
        :Address,
        :State,
        :Region,
        :Phone,
        :Email,
        :Industry,
        :Country,
        :Remarks,
        :BranchId,
        :Funded,
        :MarketedBy,
        :MarketedDate,
        :AcquisitionStatus,
        'PENDING'
    )
    """;
    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    using var transaction = connection.BeginTransaction();

    try
    {
        const int batchSize = 500;
        int inserted = 0;

        foreach (var batch in rows.Chunk(batchSize))
        {
            await using var command =
                new OracleCommand(sql, connection)
                {
                    BindByName = true,
                    ArrayBindCount = batch.Length,
                    Transaction = transaction
                };

            void AddStringArray(
                string name,
                Func<ProspectUploadStage, string?> selector,
                int size)
            {
                var values = batch
                    .Select(r => selector(r) ?? string.Empty)
                    .ToArray();

                var parameter = command.Parameters.Add(
                    name,
                    OracleDbType.Varchar2,
                    size);

                parameter.Value = values;

                parameter.ArrayBindSize = values
                    .Select(v => Math.Max(
                        1,
                        System.Text.Encoding.UTF8.GetByteCount(v)))
                    .ToArray();
            }

            var batchIds = batch
                .Select(_ => batchId)
                .ToArray();

            var batchIdParameter = command.Parameters.Add(
                "BatchId",
                OracleDbType.Int64);

            batchIdParameter.Value = batchIds;

            AddStringArray(
                "CompanyName", r => r.CompanyName, 4000);

            AddStringArray(
                "ProspectName", r => r.ProspectName, 4000);

            AddStringArray(
                "ProspectType", r => r.ProspectType, 4000);

            AddStringArray(
                "ContactPerson", r => r.ContactPerson, 800);

            AddStringArray(
                "Address", r => r.Address, 4000);

            AddStringArray(
                "State", r => r.State, 4000);

            AddStringArray(
                "Region", r => r.Region, 4000);

            AddStringArray(
                "Phone", r => r.Phone, 4000);

            AddStringArray(
                "Email", r => r.Email, 4000);

            AddStringArray(
                "Industry", r => r.Industry, 4000);

            AddStringArray(
                "Country", r => r.Country, 20);

            AddStringArray(
                "Remarks", r => r.Remarks, 1000);

	    AddStringArray(
               "BranchId", r => r.BranchId, 30);

            AddStringArray(
               "Funded", r => r.Funded, 15);

            AddStringArray(
               "MarketedBy", r => r.MarketedBy, 100);

            AddStringArray(
               "AcquisitionStatus", r => string.IsNullOrWhiteSpace(r.AcquisitionStatus)
           ? "New"  : r.AcquisitionStatus, 30);

         var marketedDateParameter = command.Parameters.Add(
             "MarketedDate", OracleDbType.Date);

marketedDateParameter.Value = batch
    .Select(r => r.MarketedDate.HasValue
        ? (object)r.MarketedDate.Value
        : DBNull.Value)
    .ToArray();

            await command.ExecuteNonQueryAsync();

            inserted += batch.Length;
        }

        transaction.Commit();
        return inserted;
    }
    catch
    {
        try
        {
            transaction.Rollback();
        }
        catch
        {
            // Preserve the original database error.
        }

        throw;
    }
}



public async Task<(int Valid, int Existing, int Errors)>
    ValidateUploadBatchAsync(long batchId)
{
    var rows = new List<(long StageId, string CompanyName, string Country)>();

    await using var appConnection =
        _connectionFactory.CreateConnection();

    await appConnection.OpenAsync();

    const string stageSql = """
        SELECT STAGE_ID, COMPANY_NAME, COUNTRY
        FROM U360PROSPECT.PROSPECT_UPLOAD_STAGE
        WHERE BATCH_ID = :BatchId
          AND VALIDATION_STATUS = 'PENDING'
        ORDER BY STAGE_ID
        """;

    await using (var command =
        new OracleCommand(stageSql, appConnection))
    {
        command.BindByName = true;

        command.Parameters.Add(
            "BatchId", OracleDbType.Int64).Value = batchId;

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add((
                Convert.ToInt64(reader["STAGE_ID"]),
                Convert.ToString(reader["COMPANY_NAME"])?.Trim() ?? "",
                Convert.ToString(reader["COUNTRY"])?.Trim() ?? ""
            ));
        }
    }

    var results = new List<(
        long StageId,
        string Status,
        string Message,
        string? AccountName,
        string? CustomerId)>();

    var cache = new Dictionary<
        (string Country, string Company),
        (string? AccountName, string? CustomerId)?>();

    await using var bankingConnection =
        _connectionFactory.CreateVisionReadOnlyConnection();

    await bankingConnection.OpenAsync();

    const string customerSql = """
        SELECT ACCOUNT_NAME, CUSTOMER_ID
        FROM BANKING.ACCOUNTS_DLY
        WHERE LE_BOOK = '01'
          AND UPPER(TRIM(COUNTRY)) = :Country
          AND UPPER(TRIM(ACCOUNT_NAME)) = :CompanyName
          AND ROWNUM = 1
        """;

    foreach (var row in rows)
    {
        var country = row.Country.ToUpperInvariant();

        if (country == "NIGERIA")
            country = "NG";

        var company = row.CompanyName.Trim().ToUpperInvariant();
        var key = (country, company);

        if (!cache.TryGetValue(key, out var match))
        {
            await using var command =
                new OracleCommand(customerSql, bankingConnection);

            command.BindByName = true;

            command.Parameters.Add(
                "Country", OracleDbType.Varchar2, 20).Value = country;

            command.Parameters.Add(
                "CompanyName", OracleDbType.Varchar2, 4000).Value = company;

            await using var reader =
                await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                match = (
                    Convert.ToString(reader["ACCOUNT_NAME"])?.Trim(),
                    Convert.ToString(reader["CUSTOMER_ID"])?.Trim()
                );
            }
            else
            {
                match = null;
            }

            cache[key] = match;
        }

        if (match.HasValue)
        {
            results.Add((
                row.StageId,
                "EXISTING CUSTOMER",
                "Company name matched an existing banking customer.",
                match.Value.AccountName,
                match.Value.CustomerId
            ));
        }
        else
        {
            results.Add((
                row.StageId,
                "VALID",
                "No matching company name found in banking accounts.",
                null,
                null
            ));
        }
    }

    using var transaction = appConnection.BeginTransaction();

    try
    {
        const string updateStageSql = """
            UPDATE U360PROSPECT.PROSPECT_UPLOAD_STAGE
            SET
                VALIDATION_STATUS = :Status,
                VALIDATION_MESSAGE = :Message,
                MATCHED_ACCOUNT_NAME = :AccountName,
                MATCHED_CUSTOMER_ID = :CustomerId
            WHERE STAGE_ID = :StageId
              AND BATCH_ID = :BatchId
            """;

        foreach (var result in results)
        {
            await using var command =
                new OracleCommand(updateStageSql, appConnection)
                {
                    BindByName = true,
                    Transaction = transaction
                };

            command.Parameters.Add(
                "Status", OracleDbType.Varchar2, 30).Value =
                result.Status;

            command.Parameters.Add(
                "Message", OracleDbType.Varchar2, 1000).Value =
                result.Message;

            command.Parameters.Add(
                "AccountName", OracleDbType.Varchar2, 4000).Value =
                (object?)result.AccountName ?? DBNull.Value;

            command.Parameters.Add(
                "CustomerId", OracleDbType.Varchar2, 15).Value =
                (object?)result.CustomerId ?? DBNull.Value;

            command.Parameters.Add(
                "StageId", OracleDbType.Int64).Value =
                result.StageId;

            command.Parameters.Add(
                "BatchId", OracleDbType.Int64).Value =
                batchId;

            await command.ExecuteNonQueryAsync();
        }

        const string updateBatchSql = """
            UPDATE U360PROSPECT.PROSPECT_UPLOAD_BATCH
            SET
                VALID_ROWS = (
                    SELECT COUNT(*)
                    FROM U360PROSPECT.PROSPECT_UPLOAD_STAGE
                    WHERE BATCH_ID = :BatchId
                      AND VALIDATION_STATUS = 'VALID'
                ),
                EXISTING_ROWS = (
                    SELECT COUNT(*)
                    FROM U360PROSPECT.PROSPECT_UPLOAD_STAGE
                    WHERE BATCH_ID = :BatchId
                      AND VALIDATION_STATUS = 'EXISTING CUSTOMER'
                ),
                ERROR_ROWS = (
                    SELECT COUNT(*)
                    FROM U360PROSPECT.PROSPECT_UPLOAD_STAGE
                    WHERE BATCH_ID = :BatchId
                      AND VALIDATION_STATUS = 'ERROR'
                ),
                BATCH_STATUS = 'VALIDATED'
            WHERE BATCH_ID = :BatchId
            """;

        await using (var command =
            new OracleCommand(updateBatchSql, appConnection)
            {
                BindByName = true,
                Transaction = transaction
            })
        {
            command.Parameters.Add(
                "BatchId", OracleDbType.Int64).Value = batchId;

            await command.ExecuteNonQueryAsync();
        }

        transaction.Commit();
    }
    catch
    {
        try
        {
            transaction.Rollback();
        }
        catch
        {
            // Preserve the original database error.
        }

        throw;
    }

    return (
        results.Count(r => r.Status == "VALID"),
        results.Count(r => r.Status == "EXISTING CUSTOMER"),
        results.Count(r => r.Status == "ERROR")
    );
}

public async Task<(int Transferred, int Duplicates)>
    TransferValidUploadBatchAsync(long batchId)
{
    var validRows = new List<ProspectUploadStage>();

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    using var transaction = connection.BeginTransaction();

    try
    {
        // Lock the VALID staging rows so they cannot be transferred
        // concurrently by another request.
        const string stageSql = """
            SELECT
                STAGE_ID,
                COUNTRY,
                COMPANY_NAME,
                PROSPECT_NAME,
                CONTACT_PERSON,
                PROSPECT_TYPE,
                INDUSTRY,
                ADDRESS,
                STATE,
                REGION,
                PHONE,
                EMAIL,
                REMARKS,
                BRANCH_ID,
                FUNDED,
                MARKETED_BY,
                MARKETED_DATE,
                ACQUISITION_STATUS
            FROM U360PROSPECT.PROSPECT_UPLOAD_STAGE
            WHERE BATCH_ID = :BatchId
              AND VALIDATION_STATUS = 'VALID'
            ORDER BY STAGE_ID
            FOR UPDATE
            """;

        await using (var command =
            new OracleCommand(stageSql, connection)
            {
                BindByName = true,
                Transaction = transaction
            })
        {
            command.Parameters.Add(
                "BatchId", OracleDbType.Int64).Value = batchId;

            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                validRows.Add(new ProspectUploadStage
                {
                    StageId = Convert.ToInt64(reader["STAGE_ID"]),
                    BatchId = batchId,
                    Country = reader["COUNTRY"]?.ToString() ?? "",
                    CompanyName = reader["COMPANY_NAME"]?.ToString() ?? "",
                    ProspectName = reader["PROSPECT_NAME"]?.ToString() ?? "",
                    ContactPerson = reader["CONTACT_PERSON"] == DBNull.Value
                        ? null : reader["CONTACT_PERSON"].ToString(),
                    ProspectType = reader["PROSPECT_TYPE"]?.ToString() ?? "",
                    Industry = reader["INDUSTRY"] == DBNull.Value
                        ? null : reader["INDUSTRY"].ToString(),
                    Address = reader["ADDRESS"] == DBNull.Value
                        ? null : reader["ADDRESS"].ToString(),
                    State = reader["STATE"] == DBNull.Value
                        ? null : reader["STATE"].ToString(),
                    Region = reader["REGION"] == DBNull.Value
                        ? null : reader["REGION"].ToString(),
                    Phone = reader["PHONE"] == DBNull.Value
                        ? null : reader["PHONE"].ToString(),
                    Email = reader["EMAIL"] == DBNull.Value
                        ? null : reader["EMAIL"].ToString(),
                    Remarks = reader["REMARKS"] == DBNull.Value
                        ? null : reader["REMARKS"].ToString(),
                    BranchId = reader["BRANCH_ID"] == DBNull.Value
                        ? null : reader["BRANCH_ID"].ToString(),
                    Funded = reader["FUNDED"] == DBNull.Value
                        ? null : reader["FUNDED"].ToString(),
                    MarketedBy = reader["MARKETED_BY"] == DBNull.Value
                        ? null : reader["MARKETED_BY"].ToString(),
                    MarketedDate = reader["MARKETED_DATE"] == DBNull.Value
                        ? null : Convert.ToDateTime(reader["MARKETED_DATE"]),
                    AcquisitionStatus =
                        reader["ACQUISITION_STATUS"] == DBNull.Value
                            ? "New"
                            : reader["ACQUISITION_STATUS"].ToString() ?? "New"
                });
            }
        }

        if (validRows.Count == 0)
        {
            transaction.Commit();
            return (0, 0);
        }

        // Load existing prospect keys to prevent duplicate insertion.
        var existingKeys = new HashSet<(
            string Country,
            string Company,
            string Prospect,
            string Branch)>();

        const string existingSql = """
            SELECT COUNTRY, COMPANY_NAME, PROSPECT_NAME, BRANCH_ID
            FROM U360PROSPECT.PROSPECT
            """;

        await using (var command =
            new OracleCommand(existingSql, connection)
            {
                Transaction = transaction
            })
        {
            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                existingKeys.Add((
                    NormalizeKeyPart(reader["COUNTRY"]),
                    NormalizeKeyPart(reader["COMPANY_NAME"]),
                    NormalizeKeyPart(reader["PROSPECT_NAME"]),
                    NormalizeKeyPart(reader["BRANCH_ID"])
                ));
            }
        }

        const string insertSql = """
            INSERT INTO U360PROSPECT.PROSPECT
            (
                COUNTRY,
                COMPANY_NAME,
                PROSPECT_NAME,
                CONTACT_PERSON,
                PROSPECT_TYPE,
                FUNDED,
                ADDRESS,
                STATE,
                REGION,
                PHONE,
                EMAIL,
                INDUSTRY,
                UBA_CUSTOMER,
                MARKETED_BY,
                MARKETED_DATE,
                BRANCH_ID,
                ACQUISITION_STATUS,
                UPLOADED_DATE,
                CONVERTED_DATE,
                REMARKS
            )
            VALUES
            (
                :Country,
                :CompanyName,
                :ProspectName,
                :ContactPerson,
                :ProspectType,
                :Funded,
                :Address,
                :State,
                :Region,
                :Phone,
                :Email,
                :Industry,
                'No',
                :MarketedBy,
                :MarketedDate,
                :BranchId,
                :AcquisitionStatus,
                SYSDATE,
                NULL,
                :Remarks
            )
            RETURNING PROSPECT_ID INTO :NewProspectId
            """;

        const string updateStageSql = """
            UPDATE U360PROSPECT.PROSPECT_UPLOAD_STAGE
            SET
                VALIDATION_STATUS = 'TRANSFERRED',
                VALIDATION_MESSAGE = 'Transferred to PROSPECT.',
                PROSPECT_ID = :ProspectId,
                TRANSFER_DATE = SYSDATE
            WHERE STAGE_ID = :StageId
              AND BATCH_ID = :BatchId
              AND VALIDATION_STATUS = 'VALID'
            """;

        int transferred = 0;
        int duplicates = 0;

        foreach (var row in validRows)
        {
            var key = (
                NormalizeKeyPart(row.Country),
                NormalizeKeyPart(row.CompanyName),
                NormalizeKeyPart(row.ProspectName),
                NormalizeKeyPart(row.BranchId));

            if (!existingKeys.Add(key))
            {
                const string duplicateSql = """
                    UPDATE U360PROSPECT.PROSPECT_UPLOAD_STAGE
                    SET
                        VALIDATION_STATUS = 'DUPLICATE',
                        VALIDATION_MESSAGE =
                            'Duplicate prospect already exists.'
                    WHERE STAGE_ID = :StageId
                      AND BATCH_ID = :BatchId
                      AND VALIDATION_STATUS = 'VALID'
                    """;

                await using var duplicateCommand =
                    new OracleCommand(duplicateSql, connection)
                    {
                        BindByName = true,
                        Transaction = transaction
                    };

                duplicateCommand.Parameters.Add(
                    "StageId", OracleDbType.Int64).Value = row.StageId;

                duplicateCommand.Parameters.Add(
                    "BatchId", OracleDbType.Int64).Value = batchId;

                await duplicateCommand.ExecuteNonQueryAsync();

                duplicates++;
                continue;
            }

            await using var insertCommand =
                new OracleCommand(insertSql, connection)
                {
                    BindByName = true,
                    Transaction = transaction
                };

            void AddString(
                string name,
                string? value,
                int size)
            {
                insertCommand.Parameters.Add(
                    name,
                    OracleDbType.Varchar2,
                    size).Value =
                    (object?)value ?? DBNull.Value;
            }

            AddString("Country", row.Country, 20);
            AddString("CompanyName", row.CompanyName, 4000);
            AddString("ProspectName", row.ProspectName, 4000);
            AddString("ContactPerson", row.ContactPerson, 800);
            AddString("ProspectType", row.ProspectType, 4000);
            AddString("Funded", row.Funded ?? "No", 15);
            AddString("Address", row.Address, 4000);
            AddString("State", row.State, 4000);
            AddString("Region", row.Region, 4000);
            AddString("Phone", row.Phone, 4000);
            AddString("Email", row.Email, 4000);
            AddString("Industry", row.Industry, 4000);
            AddString("MarketedBy", row.MarketedBy, 100);
            AddString("BranchId", row.BranchId, 30);
            AddString(
                "AcquisitionStatus",
                string.IsNullOrWhiteSpace(row.AcquisitionStatus)
                    ? "New"
                    : row.AcquisitionStatus,
                30);
            AddString("Remarks", row.Remarks, 1000);

            insertCommand.Parameters.Add(
                "MarketedDate",
                OracleDbType.Date).Value =
                row.MarketedDate.HasValue
                    ? (object)row.MarketedDate.Value
                    : DBNull.Value;

            var idParameter = insertCommand.Parameters.Add(
                "NewProspectId",
                OracleDbType.Decimal);

            idParameter.Direction =
                System.Data.ParameterDirection.Output;

            await insertCommand.ExecuteNonQueryAsync();

            var prospectId =
    ((Oracle.ManagedDataAccess.Types.OracleDecimal)idParameter.Value).Value;

            await using var updateCommand =
                new OracleCommand(updateStageSql, connection)
                {
                    BindByName = true,
                    Transaction = transaction
                };

            updateCommand.Parameters.Add(
                "ProspectId",
                OracleDbType.Varchar2,
                30).Value = prospectId.ToString();

            updateCommand.Parameters.Add(
                "StageId",
                OracleDbType.Int64).Value = row.StageId;

            updateCommand.Parameters.Add(
                "BatchId",
                OracleDbType.Int64).Value = batchId;

            int updated = await updateCommand.ExecuteNonQueryAsync();

            if (updated != 1)
            {
                throw new InvalidOperationException(
                    $"Could not mark stage row {row.StageId} as transferred.");
            }

            transferred++;
        }

        const string updateBatchSql = """
            UPDATE U360PROSPECT.PROSPECT_UPLOAD_BATCH
            SET BATCH_STATUS =
                CASE
                    WHEN EXISTS (
                        SELECT 1
                        FROM U360PROSPECT.PROSPECT_UPLOAD_STAGE
                        WHERE BATCH_ID = :BatchId
                          AND VALIDATION_STATUS = 'VALID'
                    )
                    THEN 'PARTIALLY TRANSFERRED'
                    ELSE 'TRANSFERRED'
                END
            WHERE BATCH_ID = :BatchId
            """;

        await using (var command =
            new OracleCommand(updateBatchSql, connection)
            {
                BindByName = true,
                Transaction = transaction
            })
        {
            command.Parameters.Add(
                "BatchId", OracleDbType.Int64).Value = batchId;

            await command.ExecuteNonQueryAsync();
        }

        transaction.Commit();

        return (transferred, duplicates);
    }
    catch
    {
        try
        {
            transaction.Rollback();
        }
        catch
        {
            // Preserve the original database error.
        }

        throw;
    }
}


public async Task<List<ProspectUploadStage>> GetUploadStageRowsAsync(
    long batchId)
{
    const string sql = """
        SELECT
            STAGE_ID,
            BATCH_ID,
            COUNTRY,
            COMPANY_NAME,
            PROSPECT_NAME,
            CONTACT_PERSON,
            PROSPECT_TYPE,
            INDUSTRY,
            ADDRESS,
            STATE,
            REGION,
            PHONE,
            EMAIL,
            REMARKS,
            BRANCH_ID,
            FUNDED,
            MARKETED_BY,
            MARKETED_DATE,
            ACQUISITION_STATUS,
            VALIDATION_STATUS,
            VALIDATION_MESSAGE,
            MATCHED_ACCOUNT_NAME,
            MATCHED_CUSTOMER_ID,
            PROSPECT_ID,
            TRANSFER_DATE
        FROM U360PROSPECT.PROSPECT_UPLOAD_STAGE
        WHERE BATCH_ID = :BatchId
        ORDER BY STAGE_ID
        """;

    var rows = new List<ProspectUploadStage>();

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    command.Parameters.Add(
        "BatchId",
        OracleDbType.Int64).Value = batchId;

    await using var reader =
        await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        rows.Add(new ProspectUploadStage
        {
            StageId = Convert.ToInt64(reader["STAGE_ID"]),
            BatchId = Convert.ToInt64(reader["BATCH_ID"]),
            Country = reader["COUNTRY"]?.ToString() ?? "",
            CompanyName = reader["COMPANY_NAME"]?.ToString() ?? "",
            ProspectName = reader["PROSPECT_NAME"]?.ToString() ?? "",
            ContactPerson = reader["CONTACT_PERSON"] == DBNull.Value
                ? null : reader["CONTACT_PERSON"].ToString(),
            ProspectType = reader["PROSPECT_TYPE"]?.ToString() ?? "",
            Industry = reader["INDUSTRY"] == DBNull.Value
                ? null : reader["INDUSTRY"].ToString(),
            Address = reader["ADDRESS"] == DBNull.Value
                ? null : reader["ADDRESS"].ToString(),
            State = reader["STATE"] == DBNull.Value
                ? null : reader["STATE"].ToString(),
            Region = reader["REGION"] == DBNull.Value
                ? null : reader["REGION"].ToString(),
            Phone = reader["PHONE"] == DBNull.Value
                ? null : reader["PHONE"].ToString(),
            Email = reader["EMAIL"] == DBNull.Value
                ? null : reader["EMAIL"].ToString(),
            Remarks = reader["REMARKS"] == DBNull.Value
                ? null : reader["REMARKS"].ToString(),
                        BranchId = reader["BRANCH_ID"] == DBNull.Value
                ? null : reader["BRANCH_ID"].ToString(),
            Funded = reader["FUNDED"] == DBNull.Value
                ? null : reader["FUNDED"].ToString(),
            MarketedBy = reader["MARKETED_BY"] == DBNull.Value
                ? null : reader["MARKETED_BY"].ToString(),
            MarketedDate = reader["MARKETED_DATE"] == DBNull.Value
                ? null : Convert.ToDateTime(reader["MARKETED_DATE"]),
            AcquisitionStatus =
                reader["ACQUISITION_STATUS"] == DBNull.Value
                    ? "New"
                    : reader["ACQUISITION_STATUS"].ToString() ?? "New",

            ValidationStatus =
                reader["VALIDATION_STATUS"]?.ToString() ?? "PENDING",
            ValidationMessage = reader["VALIDATION_MESSAGE"] == DBNull.Value
                ? null : reader["VALIDATION_MESSAGE"].ToString(),
            MatchedAccountName = reader["MATCHED_ACCOUNT_NAME"] == DBNull.Value
                ? null : reader["MATCHED_ACCOUNT_NAME"].ToString(),
            MatchedCustomerId = reader["MATCHED_CUSTOMER_ID"] == DBNull.Value
                ? null : reader["MATCHED_CUSTOMER_ID"].ToString(),
            ProspectId = reader["PROSPECT_ID"] == DBNull.Value
                ? null : reader["PROSPECT_ID"].ToString(),
            TransferDate = reader["TRANSFER_DATE"] == DBNull.Value
                ? null : Convert.ToDateTime(reader["TRANSFER_DATE"])
        });
    }

    return rows;
}



 // =========================================================
// UPDATE
// =========================================================
public async Task UpdateAsync(Prospect prospect)
{
    const string sql = """
        UPDATE U360PROSPECT.PROSPECT
        SET
            COUNTRY = :Country,
            COMPANY_NAME = :CompanyName,
            PROSPECT_NAME = :ProspectName,
             CONTACT_PERSON = :ContactPerson,
            PROSPECT_TYPE = :ProspectType,
            ADDRESS = :Address,
            STATE = :State,
            REGION = :Region,
            PHONE = :Phone,
            EMAIL = :Email,
            INDUSTRY = :Industry,
            MARKETED_BY = :MarketedBy,
            MARKETED_DATE = :MarketedDate,
            BRANCH_ID = :BranchId,
            ACQUISITION_STATUS = :AcquisitionStatus,
            REMARKS = :Remarks
        WHERE PROSPECT_ID = TO_NUMBER(:Id)
        """;

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    AddStringParameter(
        command,
        ":Country",
        prospect.Country);

    AddStringParameter(
        command,
        ":CompanyName",
        prospect.CompanyName);

    AddStringParameter(
        command,
        ":ProspectName",
        prospect.ProspectName);

    AddStringParameter(command, ":ContactPerson",
        prospect.ContactPerson);

    AddStringParameter(
        command,
        ":ProspectType",
        prospect.ProspectType);

    AddStringParameter(
        command,
        ":Address",
        prospect.Address);

    AddStringParameter(
        command,
        ":State",
        prospect.State);

    AddStringParameter(
        command,
        ":Region",
        prospect.Region);

    AddStringParameter(
        command,
        ":Phone",
        prospect.Phone);

    AddStringParameter(
        command,
        ":Email",
        prospect.Email);

    AddStringParameter(
        command,
        ":Industry",
        prospect.Industry);

    AddStringParameter(
        command,
        ":MarketedBy",
        prospect.MarketedBy);

    if (prospect.MarketedDate.HasValue)
    {
        command.Parameters.Add(
            new OracleParameter(
                ":MarketedDate",
                OracleDbType.Date)
            {
                Value = prospect.MarketedDate.Value
            });
    }
    else
    {
        command.Parameters.Add(
            new OracleParameter(
                ":MarketedDate",
                OracleDbType.Date)
            {
                Value = DBNull.Value
            });
    }

    AddStringParameter(
        command,
        ":BranchId",
        prospect.BranchId);

    AddStringParameter(
        command,
        ":AcquisitionStatus",
        prospect.AcquisitionStatus ?? "New");

    AddStringParameter(
        command,
        ":Remarks",
        prospect.Remarks);

    AddStringParameter(
        command,
        ":Id",
        prospect.Id);

    await command.ExecuteNonQueryAsync();
}

    // =========================================================
    // CONVERT PROSPECT TO UBA CUSTOMER
    // =========================================================
    public async Task ConvertToCustomerAsync(string id)
    {
    const string sql = """
        UPDATE U360PROSPECT.PROSPECT
        SET
            UBA_CUSTOMER = 'Yes',
            ACQUISITION_STATUS = 'Converted',
            CONVERTED_DATE = SYSDATE
        WHERE PROSPECT_ID = TO_NUMBER(:Id)
        """;

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command = new OracleCommand(sql, connection);

    command.Parameters.Add(
        new OracleParameter(":Id", OracleDbType.Varchar2)
        {
            Value = id
        });

    await command.ExecuteNonQueryAsync();
    }



public async Task<string?> VerifyAndConvertToCustomerAsync(
    string id,
    string accountNumber,
    string solId,
    string country,
    DateTime submittedOpenDate,
    string convertedBy)
{
    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    using var transaction =
        connection.BeginTransaction(IsolationLevel.ReadCommitted);

    try
    {
        // 1. Lock the application-owned prospect record.
        const string prospectSql = """
            SELECT
                UPLOADED_DATE,
                UBA_CUSTOMER,
                ACQUISITION_STATUS
            FROM U360PROSPECT.PROSPECT
            WHERE PROSPECT_ID = TO_NUMBER(:Id)
            FOR UPDATE
            """;

        DateTime? uploadedDate;
        string? ubaCustomer;
        string? acquisitionStatus;

        await using (var command =
            new OracleCommand(prospectSql, connection))
        {
            command.Transaction = transaction;
            command.BindByName = true;

            command.Parameters.Add(
                "Id", OracleDbType.Varchar2, 30).Value = id;

            await using var reader =
                await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                return "The selected prospect could not be found.";

            uploadedDate = reader.IsDBNull(0)
                ? null
                : reader.GetDateTime(0);

            ubaCustomer = reader.IsDBNull(1)
                ? null
                : reader.GetString(1);

            acquisitionStatus = reader.IsDBNull(2)
                ? null
                : reader.GetString(2);
        }

        if (!uploadedDate.HasValue)
            return "The prospect has no recorded upload date.";

        if (string.Equals(
                ubaCustomer, "Yes",
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                acquisitionStatus, "Converted",
                StringComparison.OrdinalIgnoreCase))
        {
            return "This prospect has already been converted.";
        }

        // 2. Verify the banking account through the read-only connection.
        const string accountSql = """
            SELECT
                TRUNC(ACCOUNT_OPEN_DATE) AS OPEN_DATE,
                CURRENCY,
                ACCOUNT_TYPE,
                CASE
                    WHEN CLEARED_BALANCE >= 0 THEN 'Yes'
                    ELSE 'No'
                END AS FUNDED,
                CUSTOMER_ID,
                ACCOUNT_OFFICER,
                DATE_LAST_MODIFIED,
                ACCOUNT_ATTRIBUTE_2 AS SCHM_CODE,
                COUNT(*) OVER() AS MATCH_COUNT
            FROM BANKING.ACCOUNTS_DLY
            WHERE LE_BOOK = '01'
              AND TRIM(ACCOUNT_NO) = TRIM(:AccountNo)
              AND SUBSTR(VISION_OUC, 7, 4) = :SolId
              AND UPPER(TRIM(COUNTRY)) =
                  CASE UPPER(TRIM(:Country))
                      WHEN 'NIGERIA' THEN 'NG'
                      ELSE UPPER(TRIM(:Country))
                  END
              AND ACCOUNT_OPEN_DATE IS NOT NULL
            """;

        DateTime? actualOpenDate;
        string? currency;
        string? accountType;
        string? funded;
        string? customerId;
        string? accountOfficer;
        DateTime? dateLastModified;
        string? schmCode;
        long matchCount;

        await using (var bankingConnection =
            _connectionFactory.CreateVisionReadOnlyConnection())
        {
            await bankingConnection.OpenAsync();

            await using var command =
                new OracleCommand(accountSql, bankingConnection);

            command.BindByName = true;

            command.Parameters.Add(
                "AccountNo", OracleDbType.Varchar2, 50)
                .Value = accountNumber.Trim();

            command.Parameters.Add(
                "SolId", OracleDbType.Varchar2, 4)
                .Value = solId.Trim();

            command.Parameters.Add(
                "Country", OracleDbType.Varchar2, 100)
                .Value = country.Trim();

            await using var reader =
                await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
            {
                matchCount = 0;
                actualOpenDate = null;
                currency = null;
                accountType = null;
                funded = null;
                customerId = null;
                accountOfficer = null;
                dateLastModified = null;
                schmCode = null;
            }
            else
            {
                actualOpenDate = reader.IsDBNull(
                    reader.GetOrdinal("OPEN_DATE"))
                    ? null
                    : reader.GetDateTime(
                        reader.GetOrdinal("OPEN_DATE"));

                currency = reader.IsDBNull(
                    reader.GetOrdinal("CURRENCY"))
                    ? null
                    : reader.GetString(
                        reader.GetOrdinal("CURRENCY"));

                accountType = reader.IsDBNull(
                    reader.GetOrdinal("ACCOUNT_TYPE"))
                    ? null
                    : reader.GetString(
                        reader.GetOrdinal("ACCOUNT_TYPE"));

                funded = reader.IsDBNull(
                    reader.GetOrdinal("FUNDED"))
                    ? null
                    : reader.GetString(
                        reader.GetOrdinal("FUNDED"));

                customerId = reader.IsDBNull(
                    reader.GetOrdinal("CUSTOMER_ID"))
                    ? null
                    : reader.GetString(
                        reader.GetOrdinal("CUSTOMER_ID"));

                accountOfficer = reader.IsDBNull(
                    reader.GetOrdinal("ACCOUNT_OFFICER"))
                    ? null
                    : reader.GetString(
                        reader.GetOrdinal("ACCOUNT_OFFICER"));

                dateLastModified = reader.IsDBNull(
                    reader.GetOrdinal("DATE_LAST_MODIFIED"))
                    ? null
                    : reader.GetDateTime(
                        reader.GetOrdinal("DATE_LAST_MODIFIED"));

                schmCode = reader.IsDBNull(
                    reader.GetOrdinal("SCHM_CODE"))
                    ? null
                    : reader.GetString(
                        reader.GetOrdinal("SCHM_CODE"));

                matchCount = Convert.ToInt64(
                    reader["MATCH_COUNT"]);
            }
        }

        // 3. Validate the banking account.
        if (matchCount == 0 || !actualOpenDate.HasValue)
        {
            return "No matching account was found. Check the account " +
                   "number, SOL ID and country.";
        }

        if (actualOpenDate.Value.Date != submittedOpenDate.Date)
        {
            return "The account opening date entered does not match " +
                   "the date held in the banking database.";
        }

        if (actualOpenDate.Value.Date <= uploadedDate.Value.Date)
        {
            return "The account opening date must be later than the " +
                   "prospect upload date (" +
                   uploadedDate.Value.ToString("dd-MMM-yyyy") + ").";
        }

        // 4. Update the application-owned prospect record.
        const string updateSql = """
            UPDATE U360PROSPECT.PROSPECT
            SET
                UBA_CUSTOMER = 'Yes',
                ACQUISITION_STATUS = 'Converted',
                CONVERTED_DATE = SYSDATE,
                CONVERTED_ACCOUNT_NO = :AccountNo,
                CONVERTED_SOL_ID = :SolId,
                CONVERTED_COUNTRY = :Country,
                ACCOUNT_OPEN_DATE = :OpenDate,
                CURRENCY = :Currency,
                ACCOUNT_TYPE = :AccountType,
                FUNDED = :Funded,
                CUSTOMER_ID = :CustomerId,
                ACCOUNT_OFFICER = :AccountOfficer,
                DATE_LAST_MODIFIED = :DateLastModified,
                SCHM_CODE = :SchmCode,
                CONVERTED_BY = :ConvertedBy
            WHERE PROSPECT_ID = TO_NUMBER(:Id)
              AND NVL(UBA_CUSTOMER, 'No') <> 'Yes'
              AND NVL(ACQUISITION_STATUS, 'New') <> 'Converted'
            """;

        await using (var command =
            new OracleCommand(updateSql, connection))
        {
            command.Transaction = transaction;
            command.BindByName = true;

            command.Parameters.Add(
                "AccountNo", OracleDbType.Varchar2, 50)
                .Value = accountNumber.Trim();

            command.Parameters.Add(
                "SolId", OracleDbType.Varchar2, 4)
                .Value = solId.Trim();

            command.Parameters.Add(
                "Country", OracleDbType.Varchar2, 100)
                .Value = country.Trim();

            command.Parameters.Add(
                "OpenDate", OracleDbType.Date)
                .Value = actualOpenDate.Value.Date;

            command.Parameters.Add(
                "Currency", OracleDbType.Varchar2, 3)
                .Value = string.IsNullOrWhiteSpace(currency)
                    ? DBNull.Value
                    : currency.Trim();

            command.Parameters.Add(
                "AccountType", OracleDbType.Varchar2, 10)
                .Value = string.IsNullOrWhiteSpace(accountType)
                    ? DBNull.Value
                    : accountType.Trim();

            command.Parameters.Add(
                "Funded", OracleDbType.Varchar2, 15)
                .Value = string.IsNullOrWhiteSpace(funded)
                    ? DBNull.Value
                    : funded.Trim();

            command.Parameters.Add(
                "CustomerId", OracleDbType.Varchar2, 15)
                .Value = string.IsNullOrWhiteSpace(customerId)
                    ? DBNull.Value
                    : customerId.Trim();

            command.Parameters.Add(
                "AccountOfficer", OracleDbType.Varchar2, 10)
                .Value = string.IsNullOrWhiteSpace(accountOfficer)
                    ? DBNull.Value
                    : accountOfficer.Trim();

            command.Parameters.Add(
                "DateLastModified", OracleDbType.TimeStamp)
                .Value = dateLastModified.HasValue
                    ? dateLastModified.Value
                    : DBNull.Value;

            command.Parameters.Add(
                "SchmCode", OracleDbType.Varchar2, 10)
                .Value = string.IsNullOrWhiteSpace(schmCode)
                    ? DBNull.Value
                    : schmCode.Trim();

            command.Parameters.Add(
                "ConvertedBy", OracleDbType.Varchar2, 256)
                .Value = string.IsNullOrWhiteSpace(convertedBy)
                    ? "Unknown"
                    : convertedBy.Trim();

            command.Parameters.Add(
                "Id", OracleDbType.Varchar2, 30)
                .Value = id;

            int rowsUpdated =
                await command.ExecuteNonQueryAsync();

            if (rowsUpdated != 1)
                return "The prospect was not converted. Refresh and retry.";
        }

        // 5. Commit the prospect update.
        transaction.Commit();

        return null;
    }
    catch
    {
        try
        {
            transaction.Rollback();
        }
        catch
        {
            // Preserve the original exception.
        }

        throw;
    }
}




    // =========================================================
    // DELETE
    // =========================================================
    public async Task DeleteAsync(string id)
    {
        const string sql = """
            DELETE FROM U360PROSPECT.PROSPECT
            WHERE PROSPECT_ID = TO_NUMBER(:Id)
            """;

        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync();

        await using var command =
            new OracleCommand(sql, connection);

        command.BindByName = true;

        AddStringParameter(
            command,
            ":Id",
            id);

        await command.ExecuteNonQueryAsync();
    }


    // =========================================================
    // DOWNLOAD
    // =========================================================
public async Task<List<Prospect>> GetAllForDownloadAsync(
    string? searchTerm,
    string? country,
    string? region,
    string? prospectType,
    string? ubaCustomer)
{
    var whereConditions = new List<string>();

    var parameters = new List<OracleParameter>();

    // =====================================================
    // SEARCH
    // =====================================================
    if (!string.IsNullOrWhiteSpace(searchTerm))
    {
        whereConditions.Add("""
            (
                LOWER(COMPANY_NAME) LIKE LOWER(:SearchTerm)
                OR LOWER(PROSPECT_NAME) LIKE LOWER(:SearchTerm)
                OR LOWER(PROSPECT_TYPE) LIKE LOWER(:SearchTerm)
                OR LOWER(INDUSTRY) LIKE LOWER(:SearchTerm)
                OR LOWER(COUNTRY) LIKE LOWER(:SearchTerm)
                OR LOWER(REGION) LIKE LOWER(:SearchTerm)
            )
            """);

        parameters.Add(
            new OracleParameter(
                ":SearchTerm",
                OracleDbType.Varchar2)
            {
                Value = $"%{searchTerm.Trim()}%"
            });
    }

    // =====================================================
    // COUNTRY
    // =====================================================
    if (!string.IsNullOrWhiteSpace(country))
    {
        whereConditions.Add(
            "LOWER(COUNTRY) = LOWER(:Country)");

        parameters.Add(
            new OracleParameter(
                ":Country",
                OracleDbType.Varchar2)
            {
                Value = country.Trim()
            });
    }

    // =====================================================
    // REGION
    // =====================================================
    if (!string.IsNullOrWhiteSpace(region))
    {
        whereConditions.Add(
            "LOWER(REGION) = LOWER(:Region)");

        parameters.Add(
            new OracleParameter(
                ":Region",
                OracleDbType.Varchar2)
            {
                Value = region.Trim()
            });
    }

    // =====================================================
    // PROSPECT TYPE
    // =====================================================
    if (!string.IsNullOrWhiteSpace(prospectType))
    {
        whereConditions.Add(
            "LOWER(PROSPECT_TYPE) = LOWER(:ProspectType)");

        parameters.Add(
            new OracleParameter(
                ":ProspectType",
                OracleDbType.Varchar2)
            {
                Value = prospectType.Trim()
            });
    }

    // =====================================================
    // UBA CUSTOMER
    // =====================================================
    if (!string.IsNullOrWhiteSpace(ubaCustomer))
    {
        whereConditions.Add(
            "LOWER(UBA_CUSTOMER) = LOWER(:UbaCustomer)");

        parameters.Add(
            new OracleParameter(
                ":UbaCustomer",
                OracleDbType.Varchar2)
            {
                Value = ubaCustomer.Trim()
            });
    }

    var whereClause =
        whereConditions.Count > 0
            ? "WHERE " + string.Join(
                " AND ",
                whereConditions)
            : "";

    // =====================================================
    // DOWNLOAD QUERY
    // =====================================================
    var sql = $"""
        SELECT
            PROSPECT_ID AS PROSPECT_ID,
            COUNTRY,
            COMPANY_NAME,
            PROSPECT_NAME,
            CONTACT_PERSON,
            PROSPECT_TYPE,
            FUNDED,
            ADDRESS,
            STATE,
            REGION,
            PHONE,
            EMAIL,
            INDUSTRY,
            UBA_CUSTOMER,
            MARKETED_BY,
            MARKETED_DATE,
            BRANCH_ID,
            ACQUISITION_STATUS,
            UPLOADED_DATE,
            CONVERTED_DATE,
            REMARKS
        FROM U360PROSPECT.PROSPECT
        {whereClause}
        ORDER BY COUNTRY, REGION, PROSPECT_NAME
        """;

    var prospects = new List<Prospect>();

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    foreach (var parameter in parameters)
    {
        command.Parameters.Add(parameter);
    }

    await using var reader =
        await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        prospects.Add(MapProspect(reader));
    }

    return prospects;
}
    // =========================================================
    // CHECK DUPLICATE PROSPECT
    // =========================================================
// =========================================================
// CHECK DUPLICATE PROSPECT
// =========================================================
public async Task<bool> ExistsAsync(
    string country,
    string companyName,
    string prospectName,
    string? branchId,
    string? id = null)
{
    var sql = """
        SELECT COUNT(*)
        FROM U360PROSPECT.PROSPECT
        WHERE LOWER(COUNTRY) = LOWER(:Country)
          AND LOWER(COMPANY_NAME) = LOWER(:CompanyName)
          AND LOWER(PROSPECT_NAME) = LOWER(:ProspectName)
          AND (
                LOWER(BRANCH_ID) = LOWER(:BranchId)
                OR (
                    BRANCH_ID IS NULL
                    AND :BranchId IS NULL
                )
              )
        """;

    if (!string.IsNullOrWhiteSpace(id))
    {
        sql += """
            AND PROSPECT_ID <> TO_NUMBER(:Id)
            """;
    }

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    AddStringParameter(
        command,
        ":Country",
        country);

    AddStringParameter(
        command,
        ":CompanyName",
        companyName);

    AddStringParameter(
        command,
        ":ProspectName",
        prospectName);

    AddStringParameter(
        command,
        ":BranchId",
        branchId);

    if (!string.IsNullOrWhiteSpace(id))
    {
        AddStringParameter(
            command,
            ":Id",
            id);
    }

    var count =
        Convert.ToInt32(
            await command.ExecuteScalarAsync());

    return count > 0;
}


// =========================================================
// DASHBOARD SUMMARY
// =========================================================
public async Task<DashboardSummary> GetDashboardSummaryAsync(
    string? country = null,
    string? region = null,
    string? branchId = null,
    DateTime? startDate = null,
    DateTime? endDate = null)
{
    var whereConditions = new List<string>();
    var parameters = new List<OracleParameter>();

    if (!string.IsNullOrWhiteSpace(country))
    {
        whereConditions.Add(
            "LOWER(COUNTRY) = LOWER(:Country)");

        parameters.Add(
            new OracleParameter(
                ":Country",
                OracleDbType.Varchar2)
            {
                Value = country.Trim()
            });
    }

    if (!string.IsNullOrWhiteSpace(region))
    {
        whereConditions.Add(
            "LOWER(REGION) = LOWER(:Region)");

        parameters.Add(
            new OracleParameter(
                ":Region",
                OracleDbType.Varchar2)
            {
                Value = region.Trim()
            });
    }

    if (!string.IsNullOrWhiteSpace(branchId))
    {
        whereConditions.Add(
            "LOWER(BRANCH_ID) = LOWER(:BranchId)");

        parameters.Add(
            new OracleParameter(
                ":BranchId",
                OracleDbType.Varchar2)
            {
                Value = branchId.Trim()
            });
    }

    if (startDate.HasValue)
{
    whereConditions.Add(
        "UPLOADED_DATE >= :StartDate");

    parameters.Add(
        new OracleParameter(
            ":StartDate",
            OracleDbType.Date)
        {
            Value = startDate.Value.Date
        });
}

if (endDate.HasValue)
{
    whereConditions.Add(
        "UPLOADED_DATE < :EndDate");

    parameters.Add(
        new OracleParameter(
            ":EndDate",
            OracleDbType.Date)
        {
            Value = endDate.Value.Date.AddDays(1)
        });
}

    var whereClause =
        whereConditions.Count > 0
            ? "WHERE " + string.Join(
                " AND ",
                whereConditions)
            : "";

    var sql = $"""
        SELECT
            COUNT(*) AS TOTAL_PROSPECTS,

            SUM(
                CASE
                    WHEN UBA_CUSTOMER = 'No'
                    THEN 1
                    ELSE 0
                END
            ) AS ACTIVE_PROSPECTS,

            SUM(
                CASE
                    WHEN UBA_CUSTOMER = 'Yes'
                    THEN 1
                    ELSE 0
                END
            ) AS CONVERTED_CUSTOMERS,

            SUM(
                CASE
                    WHEN ACQUISITION_STATUS = 'New'
                    THEN 1
                    ELSE 0
                END
            ) AS NEW_COUNT,

            SUM(
                CASE
                    WHEN ACQUISITION_STATUS = 'Contacted'
                    THEN 1
                    ELSE 0
                END
            ) AS CONTACTED_COUNT,

            SUM(
                CASE
                    WHEN ACQUISITION_STATUS = 'Engaged'
                    THEN 1
                    ELSE 0
                END
            ) AS ENGAGED_COUNT,

            SUM(
                CASE
                    WHEN ACQUISITION_STATUS = 'Interested'
                    THEN 1
                    ELSE 0
                END
            ) AS INTERESTED_COUNT,

            SUM(
                CASE
                    WHEN ACQUISITION_STATUS = 'Not Interested'
                    THEN 1
                    ELSE 0
                END
            ) AS NOT_INTERESTED_COUNT,

            SUM(
                CASE
                    WHEN ACQUISITION_STATUS = 'Lost'
                    THEN 1
                    ELSE 0
                END
            ) AS LOST_COUNT,

            SUM(
                CASE
                    WHEN ACQUISITION_STATUS = 'Converted'
                    THEN 1
                    ELSE 0
                END
            ) AS CONVERTED_COUNT,

        CAST(
                AVG(
                    CASE
                        WHEN UBA_CUSTOMER = 'Yes'
                             AND UPLOADED_DATE IS NOT NULL
                             AND CONVERTED_DATE IS NOT NULL
                        THEN CONVERTED_DATE - UPLOADED_DATE
                        ELSE NULL
                    END
                ) AS BINARY_DOUBLE
            ) AS AVG_CONVERSION_DAYS

        FROM U360PROSPECT.PROSPECT
        {whereClause}
        """;

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    foreach (var parameter in parameters)
    {
        command.Parameters.Add(parameter);
    }

    await using var reader =
        await command.ExecuteReaderAsync();

    if (!await reader.ReadAsync())
    {
        return new DashboardSummary();
    }

    var totalProspects =
        reader.IsDBNull(
            reader.GetOrdinal("TOTAL_PROSPECTS"))
            ? 0
            : Convert.ToInt32(
                reader["TOTAL_PROSPECTS"]);

    var convertedCustomers =
        reader.IsDBNull(
            reader.GetOrdinal("CONVERTED_CUSTOMERS"))
            ? 0
            : Convert.ToInt32(
                reader["CONVERTED_CUSTOMERS"]);

    var averageConversionDays = 0m;

if (!reader.IsDBNull(
        reader.GetOrdinal("AVG_CONVERSION_DAYS")))
{
    averageConversionDays =
        Convert.ToDecimal(
            reader.GetDouble(
                reader.GetOrdinal(
                    "AVG_CONVERSION_DAYS")));
}


    var conversionRate =
        totalProspects > 0
            ? Math.Round(
                (decimal)convertedCustomers /
                totalProspects * 100,
                2)
            : 0;

    return new DashboardSummary
    {
        TotalProspects = totalProspects,

        ActiveProspects =
            reader.IsDBNull(
                reader.GetOrdinal("ACTIVE_PROSPECTS"))
                ? 0
                : Convert.ToInt32(
                    reader["ACTIVE_PROSPECTS"]),

        ConvertedCustomers = convertedCustomers,

        ConversionRate = conversionRate,

        AverageConversionDays =
            Math.Round(
                averageConversionDays,
                2),

        NewCount =
            reader.IsDBNull(
                reader.GetOrdinal("NEW_COUNT"))
                ? 0
                : Convert.ToInt32(
                    reader["NEW_COUNT"]),

        ContactedCount =
            reader.IsDBNull(
                reader.GetOrdinal("CONTACTED_COUNT"))
                ? 0
                : Convert.ToInt32(
                    reader["CONTACTED_COUNT"]),

        EngagedCount =
            reader.IsDBNull(
                reader.GetOrdinal("ENGAGED_COUNT"))
                ? 0
                : Convert.ToInt32(
                    reader["ENGAGED_COUNT"]),

        InterestedCount =
            reader.IsDBNull(
                reader.GetOrdinal("INTERESTED_COUNT"))
                ? 0
                : Convert.ToInt32(
                    reader["INTERESTED_COUNT"]),

        NotInterestedCount =
            reader.IsDBNull(
                reader.GetOrdinal("NOT_INTERESTED_COUNT"))
                ? 0
                : Convert.ToInt32(
                    reader["NOT_INTERESTED_COUNT"]),

        LostCount =
            reader.IsDBNull(
                reader.GetOrdinal("LOST_COUNT"))
                ? 0
                : Convert.ToInt32(
                    reader["LOST_COUNT"]),

        ConvertedCount =
            reader.IsDBNull(
                reader.GetOrdinal("CONVERTED_COUNT"))
                ? 0
                : Convert.ToInt32(
                    reader["CONVERTED_COUNT"])
    };
}

public async Task<List<BranchPerformance>>
    GetBranchPerformanceAsync(
        string? country = null,
        string? region = null,
        DateTime? startDate = null,
        DateTime? endDate = null)
{
    var whereConditions = new List<string>();
    var parameters = new List<OracleParameter>();

    if (!string.IsNullOrWhiteSpace(country))
    {
        whereConditions.Add(
            "LOWER(COUNTRY) = LOWER(:Country)");

        parameters.Add(
            new OracleParameter(
                ":Country",
                OracleDbType.Varchar2)
            {
                Value = country.Trim()
            });
    }

    if (!string.IsNullOrWhiteSpace(region))
    {
        whereConditions.Add(
            "LOWER(REGION) = LOWER(:Region)");

        parameters.Add(
            new OracleParameter(
                ":Region",
                OracleDbType.Varchar2)
            {
                Value = region.Trim()
            });
    }

    if (startDate.HasValue)
    {
        whereConditions.Add(
            "UPLOADED_DATE >= :StartDate");

        parameters.Add(
            new OracleParameter(
                ":StartDate",
                OracleDbType.Date)
            {
                Value = startDate.Value.Date
            });
    }

    if (endDate.HasValue)
    {
        whereConditions.Add(
            "UPLOADED_DATE < :EndDate");

        parameters.Add(
            new OracleParameter(
                ":EndDate",
                OracleDbType.Date)
            {
                Value = endDate.Value.Date.AddDays(1)
            });
    }

    whereConditions.Add(
        "BRANCH_ID IS NOT NULL");

    whereConditions.Add(
        "TRIM(BRANCH_ID) IS NOT NULL");

    var whereClause =
        "WHERE " +
        string.Join(
            " AND ",
            whereConditions);

    var sql = $"""
        SELECT
            TRIM(BRANCH_ID) AS BRANCH_ID,
            COUNT(*) AS TOTAL_PROSPECTS,
            SUM(
                CASE
                    WHEN UBA_CUSTOMER = 'Yes'
                    THEN 1
                    ELSE 0
                END
            ) AS CONVERTED_CUSTOMERS
        FROM U360PROSPECT.PROSPECT
        {whereClause}
        GROUP BY TRIM(BRANCH_ID)
        ORDER BY TOTAL_PROSPECTS DESC
        """;

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    foreach (var parameter in parameters)
    {
        command.Parameters.Add(parameter);
    }

    var results =
        new List<BranchPerformance>();

    await using var reader =
        await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        var totalProspects =
            Convert.ToInt32(
                reader["TOTAL_PROSPECTS"]);

        var convertedCustomers =
            reader.IsDBNull(
                reader.GetOrdinal("CONVERTED_CUSTOMERS"))
                ? 0
                : Convert.ToInt32(
                    reader["CONVERTED_CUSTOMERS"]);

        var conversionRate =
            totalProspects > 0
                ? Math.Round(
                    (decimal)convertedCustomers /
                    totalProspects * 100,
                    2)
                : 0;

        results.Add(
            new BranchPerformance
            {
                BranchId =
                    reader["BRANCH_ID"]?.ToString()
                    ?? string.Empty,

                TotalProspects =
                    totalProspects,

                ConvertedCustomers =
                    convertedCustomers,

                ConversionRate =
                    conversionRate
            });
    }

    return results;
}


    public async Task<List<MarketerPerformance>>
    GetMarketerPerformanceAsync(
        string? country = null,
        string? region = null,
        DateTime? startDate = null,
        DateTime? endDate = null)
{
    var whereConditions = new List<string>();
    var parameters = new List<OracleParameter>();

    if (!string.IsNullOrWhiteSpace(country))
    {
        whereConditions.Add(
            "LOWER(COUNTRY) = LOWER(:Country)");

        parameters.Add(
            new OracleParameter(
                ":Country",
                OracleDbType.Varchar2)
            {
                Value = country.Trim()
            });
    }

    if (!string.IsNullOrWhiteSpace(region))
    {
        whereConditions.Add(
            "LOWER(REGION) = LOWER(:Region)");

        parameters.Add(
            new OracleParameter(
                ":Region",
                OracleDbType.Varchar2)
            {
                Value = region.Trim()
            });
    }

    if (startDate.HasValue)
    {
        whereConditions.Add(
            "UPLOADED_DATE >= :StartDate");

        parameters.Add(
            new OracleParameter(
                ":StartDate",
                OracleDbType.Date)
            {
                Value = startDate.Value.Date
            });
    }

    if (endDate.HasValue)
    {
        whereConditions.Add(
            "UPLOADED_DATE < :EndDate");

        parameters.Add(
            new OracleParameter(
                ":EndDate",
                OracleDbType.Date)
            {
                Value = endDate.Value.Date.AddDays(1)
            });
    }

    whereConditions.Add(
        "MARKETED_BY IS NOT NULL");

    whereConditions.Add(
        "TRIM(MARKETED_BY) IS NOT NULL");

    var whereClause =
        "WHERE " +
        string.Join(
            " AND ",
            whereConditions);

    var sql = $"""
        SELECT
            TRIM(MARKETED_BY) AS MARKETER,
            COUNT(*) AS TOTAL_PROSPECTS,
            SUM(
                CASE
                    WHEN UBA_CUSTOMER = 'Yes'
                    THEN 1
                    ELSE 0
                END
            ) AS CONVERTED_CUSTOMERS
        FROM U360PROSPECT.PROSPECT
        {whereClause}
        GROUP BY TRIM(MARKETED_BY)
        ORDER BY TOTAL_PROSPECTS DESC
        """;

    await using var connection =
        _connectionFactory.CreateConnection();

    await connection.OpenAsync();

    await using var command =
        new OracleCommand(sql, connection);

    command.BindByName = true;

    foreach (var parameter in parameters)
    {
        command.Parameters.Add(parameter);
    }

    var results =
        new List<MarketerPerformance>();

    await using var reader =
        await command.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        var totalProspects =
            Convert.ToInt32(
                reader["TOTAL_PROSPECTS"]);

        var convertedCustomers =
            reader.IsDBNull(
                reader.GetOrdinal("CONVERTED_CUSTOMERS"))
                ? 0
                : Convert.ToInt32(
                    reader["CONVERTED_CUSTOMERS"]);

        var conversionRate =
            totalProspects > 0
                ? Math.Round(
                    (decimal)convertedCustomers /
                    totalProspects * 100,
                    2)
                : 0;

        results.Add(
            new MarketerPerformance
            {
                Marketer =
                    reader["MARKETER"]?.ToString()
                    ?? string.Empty,

                TotalProspects =
                    totalProspects,

                ConvertedCustomers =
                    convertedCustomers,

                ConversionRate =
                    conversionRate
            });
    }

    return results;
}

    // =========================================================
    // MAP ORACLE READER TO MODEL
    // =========================================================
    private static Prospect MapProspect(
    OracleDataReader reader)
    {
    return new Prospect
    {
        Id = Convert.ToString(
        reader["PROSPECT_ID"],
        System.Globalization.CultureInfo.InvariantCulture),
        Country = GetString(reader, "COUNTRY") ?? string.Empty,
        CompanyName = GetString(reader, "COMPANY_NAME") ?? string.Empty,
        ProspectName = GetString(reader, "PROSPECT_NAME") ?? string.Empty,
	ContactPerson = GetString(reader, "CONTACT_PERSON"),
        ProspectType = GetString(reader, "PROSPECT_TYPE") ?? string.Empty,
	Funded = GetString(reader, "FUNDED"),
        Address = GetString(reader, "ADDRESS"),
        State = GetString(reader, "STATE"),
        Region = GetString(reader, "REGION"),
        Phone = GetString(reader, "PHONE"),
        Email = GetString(reader, "EMAIL"),
        Industry = GetString(reader, "INDUSTRY") ?? string.Empty,

        UbaCustomer = GetString(reader, "UBA_CUSTOMER") ?? "No",

        MarketedBy = GetString(reader, "MARKETED_BY"),

        MarketedDate = GetDateTime(reader, "MARKETED_DATE"),

	BranchId = GetString(reader, "BRANCH_ID"),

        UploadedDate = GetDateTime(reader, "UPLOADED_DATE"),

        ConvertedDate = GetDateTime(reader, "CONVERTED_DATE"),

        AcquisitionStatus =
            GetString(reader, "ACQUISITION_STATUS") ?? "New",

        Remarks = GetString(reader, "REMARKS")
     };
    }


    // =========================================================
    // HELPER
    // =========================================================
    private static string? GetString(
        OracleDataReader reader,
        string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);

        return reader.IsDBNull(ordinal)
            ? null
            : reader.GetValue(ordinal)?.ToString();
    }

    private static DateTime? GetDateTime(
    OracleDataReader reader,
    string columnName)
    {
    var ordinal = reader.GetOrdinal(columnName);

    return reader.IsDBNull(ordinal)
        ? null
        : reader.GetDateTime(ordinal);
    }


    private static void AddStringParameter(
        OracleCommand command,
        string name,
        string? value)
    {
        command.Parameters.Add(
            new OracleParameter(
                name,
                OracleDbType.Varchar2)
            {
                Value = string.IsNullOrWhiteSpace(value)
                    ? DBNull.Value
                    : value.Trim()
            });
    }
}
