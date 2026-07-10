using System.Data;
using DmsSharePointApi.DTOs;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

namespace DmsSharePointApi.Services
{
    public class CommitteeService
    {
        private readonly IConfiguration _configuration;
        private readonly IMemoryCache _cache;
        private readonly ILogger<CommitteeService> _logger;

        public CommitteeService(IConfiguration configuration, IMemoryCache cache, ILogger<CommitteeService> logger)
        {
            _configuration = configuration;
            _cache = cache;
            _logger = logger;
        }

        public async Task<List<CommitteeDto>> GetAllAsync(bool includeInactive = false)
        {
            var cacheKey = includeInactive ? "committees:all" : "committees:active";
            if (_cache.TryGetValue(cacheKey, out List<CommitteeDto>? cachedCommittees))
            {
                _logger.LogInformation("Committees returned from cache. IncludeInactive: {IncludeInactive}, Count: {Count}", includeInactive, cachedCommittees!.Count);
                return cachedCommittees!;
            }

            var startedAt = System.Diagnostics.Stopwatch.StartNew();
            var committees = new List<CommitteeDto>();

            await using var connection = CreateConnection();
            await connection.OpenAsync();
            await using var command = new SqlCommand("dbo.usp_GetCommittees", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@IncludeInactive", includeInactive);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                committees.Add(Map(reader));
            }

            _cache.Set(cacheKey, committees, TimeSpan.FromMinutes(10));
            _logger.LogInformation(
                "Committees loaded from database in {ElapsedMs} ms. IncludeInactive: {IncludeInactive}, Count: {Count}",
                startedAt.ElapsedMilliseconds,
                includeInactive,
                committees.Count);

            return committees;
        }

        public async Task<CommitteeDto?> GetByIdAsync(int id)
        {
            await using var connection = CreateConnection();
            await connection.OpenAsync();
            await using var command = new SqlCommand("dbo.usp_GetCommitteeById", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@CommitteeId", id);

            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return null;
            }

            return Map(reader);
        }

        public async Task<CommitteeDto> CreateAsync(SaveCommitteeRequest request)
        {
            ValidateRequest(request);

            await using var connection = CreateConnection();
            await connection.OpenAsync();
            await using var command = new SqlCommand("dbo.usp_CreateCommittee", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            AddCommonParameters(command, request);

            var insertedId = Convert.ToInt32(await command.ExecuteScalarAsync());
            ClearCommitteeCache();
            return (await GetByIdAsync(insertedId))!;
        }

        public async Task<CommitteeDto?> UpdateAsync(int id, SaveCommitteeRequest request)
        {
            ValidateRequest(request);

            try
            {
                await using var connection = CreateConnection();
                await connection.OpenAsync();
                await using var command = new SqlCommand("dbo.usp_UpdateCommittee", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                command.Parameters.AddWithValue("@CommitteeId", id);
                AddCommonParameters(command, request);

                await using var reader = await command.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    return null;
                }

                ClearCommitteeCache();
                return Map(reader);
            }
            catch (SqlException ex) when (ex.Number == 50001)
            {
                return null;
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            try
            {
                await using var connection = CreateConnection();
                await connection.OpenAsync();
                await using var command = new SqlCommand("dbo.usp_DeleteCommittee", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };
                command.Parameters.AddWithValue("@CommitteeId", id);

                await command.ExecuteNonQueryAsync();
                ClearCommitteeCache();
                return true;
            }
            catch (SqlException ex) when (ex.Number == 50002)
            {
                throw new InvalidOperationException("Delete child committees before deleting this committee.");
            }
            catch (SqlException ex) when (ex.Number == 50003)
            {
                return false;
            }
        }

        private void ClearCommitteeCache()
        {
            _cache.Remove("committees:active");
            _cache.Remove("committees:all");
        }

        private static void ValidateRequest(SaveCommitteeRequest? request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CommitteeName))
                throw new InvalidOperationException("Committee name is required.");
        }

        private static void AddCommonParameters(SqlCommand command, SaveCommitteeRequest request)
        {
            command.Parameters.AddWithValue("@CommitteeName", request.CommitteeName!.Trim());
            command.Parameters.AddWithValue("@Description", (object?)request.Description?.Trim() ?? DBNull.Value);
            command.Parameters.AddWithValue("@ParentCommitteeId", (object?)request.ParentCommitteeId ?? DBNull.Value);
            command.Parameters.AddWithValue("@SortOrder", request.SortOrder);
            command.Parameters.AddWithValue("@IconKey", (object?)request.IconKey?.Trim() ?? DBNull.Value);
            command.Parameters.AddWithValue("@ColorHex", (object?)request.ColorHex?.Trim() ?? DBNull.Value);
            command.Parameters.AddWithValue("@IsActive", request.IsActive);
        }

        private SqlConnection CreateConnection()
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("DefaultConnection is not configured.");
            }

            return new SqlConnection(connectionString);
        }

        private static CommitteeDto Map(SqlDataReader reader)
        {
            return new CommitteeDto
            {
                CommitteeId = reader.GetInt32(reader.GetOrdinal("CommitteeId")),
                CommitteeName = reader.IsDBNull(reader.GetOrdinal("CommitteeName")) ? string.Empty : reader.GetString(reader.GetOrdinal("CommitteeName")),
                Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
                ParentCommitteeId = reader.IsDBNull(reader.GetOrdinal("ParentCommitteeId")) ? null : reader.GetInt32(reader.GetOrdinal("ParentCommitteeId")),
                SortOrder = reader.GetInt32(reader.GetOrdinal("SortOrder")),
                IconKey = reader.IsDBNull(reader.GetOrdinal("IconKey")) ? null : reader.GetString(reader.GetOrdinal("IconKey")),
                ColorHex = reader.IsDBNull(reader.GetOrdinal("ColorHex")) ? null : reader.GetString(reader.GetOrdinal("ColorHex")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
            };
        }
    }
}
