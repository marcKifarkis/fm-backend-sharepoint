using DmsSharePointApi.Data;
using DmsSharePointApi.DTOs;
using DmsSharePointApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace DmsSharePointApi.Services
{
    public class CommitteeService
    {
        private readonly ApplicationDbContext _db;
        private readonly IMemoryCache _cache;
        private readonly ILogger<CommitteeService> _logger;

        public CommitteeService(ApplicationDbContext db, IMemoryCache cache, ILogger<CommitteeService> logger)
        {
            _db = db;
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
            var query = _db.Committees.AsNoTracking();
            if (!includeInactive)
            {
                query = query.Where(c => c.IsActive);
            }

            var committees = await query
                .OrderBy(c => c.ParentCommitteeId)
                .ThenBy(c => c.SortOrder)
                .ThenBy(c => c.CommitteeName)
                .Select(c => Map(c))
                .ToListAsync();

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
            var committee = await _db.Committees.AsNoTracking()
                .FirstOrDefaultAsync(c => c.CommitteeId == id);

            return committee == null ? null : Map(committee);
        }

        public async Task<CommitteeDto> CreateAsync(SaveCommitteeRequest request)
        {
            var committee = new Committee();
            Apply(committee, request);
            _db.Committees.Add(committee);
            await _db.SaveChangesAsync();
            ClearCommitteeCache();
            return Map(committee);
        }

        public async Task<CommitteeDto?> UpdateAsync(int id, SaveCommitteeRequest request)
        {
            var committee = await _db.Committees.FirstOrDefaultAsync(c => c.CommitteeId == id);
            if (committee == null)
                return null;

            Apply(committee, request);
            await _db.SaveChangesAsync();
            ClearCommitteeCache();
            return Map(committee);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var committee = await _db.Committees.FirstOrDefaultAsync(c => c.CommitteeId == id);
            if (committee == null)
                return false;

            var hasChildren = await _db.Committees.AnyAsync(c => c.ParentCommitteeId == id);
            if (hasChildren)
                throw new InvalidOperationException("Delete child committees before deleting this committee.");

            _db.Committees.Remove(committee);
            await _db.SaveChangesAsync();
            ClearCommitteeCache();
            return true;
        }

        private void ClearCommitteeCache()
        {
            _cache.Remove("committees:active");
            _cache.Remove("committees:all");
        }

        private static void Apply(Committee committee, SaveCommitteeRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CommitteeName))
                throw new InvalidOperationException("Committee name is required.");

            committee.CommitteeName = request.CommitteeName?.Trim()
                ?? throw new InvalidOperationException("Committee name is required.");
            committee.Description = request.Description?.Trim();
            committee.ParentCommitteeId = request.ParentCommitteeId;
            committee.SortOrder = request.SortOrder;
            committee.IconKey = request.IconKey?.Trim();
            committee.ColorHex = request.ColorHex?.Trim();
            committee.IsActive = request.IsActive;
        }

        private static CommitteeDto Map(Committee committee)
        {
            return new CommitteeDto
            {
                CommitteeId = committee.CommitteeId,
                CommitteeName = committee.CommitteeName ?? "",
                Description = committee.Description,
                ParentCommitteeId = committee.ParentCommitteeId,
                SortOrder = committee.SortOrder,
                IconKey = committee.IconKey,
                ColorHex = committee.ColorHex,
                IsActive = committee.IsActive
            };
        }
    }
}
