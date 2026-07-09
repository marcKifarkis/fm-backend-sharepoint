using DmsSharePointApi.DTOs;
using DmsSharePointApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace DmsSharePointApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CommitteeController : ControllerBase
    {
        private readonly CommitteeService _committeeService;
        private readonly ILogger<CommitteeController> _logger;

        public CommitteeController(CommitteeService committeeService, ILogger<CommitteeController> logger)
        {
            _committeeService = committeeService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<CommitteeDto>>>> GetAll([FromQuery] bool includeInactive = false)
        {
            var startedAt = System.Diagnostics.Stopwatch.StartNew();
            var committees = await _committeeService.GetAllAsync(includeInactive);
            _logger.LogInformation(
                "GET /api/committee completed in {ElapsedMs} ms. IncludeInactive: {IncludeInactive}, Count: {Count}",
                startedAt.ElapsedMilliseconds,
                includeInactive,
                committees.Count);
            return Ok(ApiResponse<List<CommitteeDto>>.Ok(committees));
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<ApiResponse<CommitteeDto>>> GetById(int id)
        {
            var committee = await _committeeService.GetByIdAsync(id);
            return committee == null
                ? NotFound(ApiResponse<CommitteeDto>.Fail("Committee was not found."))
                : Ok(ApiResponse<CommitteeDto>.Ok(committee));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<CommitteeDto>>> Create([FromBody] SaveCommitteeRequest request)
        {
            try
            {
                var committee = await _committeeService.CreateAsync(request);
                return CreatedAtAction(
                    nameof(GetById),
                    new { id = committee.CommitteeId },
                    ApiResponse<CommitteeDto>.Ok(committee, "Committee created successfully."));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<CommitteeDto>.Fail(ex.Message));
            }
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<ApiResponse<CommitteeDto>>> Update(int id, [FromBody] SaveCommitteeRequest request)
        {
            try
            {
                var committee = await _committeeService.UpdateAsync(id, request);
                return committee == null
                    ? NotFound(ApiResponse<CommitteeDto>.Fail("Committee was not found."))
                    : Ok(ApiResponse<CommitteeDto>.Ok(committee, "Committee updated successfully."));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<CommitteeDto>.Fail(ex.Message));
            }
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(int id)
        {
            try
            {
                return await _committeeService.DeleteAsync(id)
                    ? Ok(ApiResponse<object>.Ok(null, "Committee deleted successfully."))
                    : NotFound(ApiResponse<object>.Fail("Committee was not found."));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<object>.Fail(ex.Message));
            }
        }
    }
}
