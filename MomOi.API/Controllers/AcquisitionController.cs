using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MomOi.API.DTOs.Acquisition;
using MomOi.API.Models.Identity;
using MomOi.API.Services.Acquisition;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace MomOi.API.Controllers
{
    /// <summary>
    /// Admin xem mẹ đến từ đâu (UTM lúc đăng ký): thống kê theo nguồn / bài viết,
    /// danh sách tài khoản kèm nguồn, sửa nguồn khi ghi nhận sai (có lịch sử).
    /// from/to lọc theo ngày đăng ký, to là mốc KHÔNG bao gồm.
    /// </summary>
    [Authorize(Roles = AppRoles.Admin)]
    [ApiController]
    [Route("api/admin/acquisition")]
    public class AcquisitionController : ControllerBase
    {
        private readonly IAcquisitionService _service;

        public AcquisitionController(IAcquisitionService service)
        {
            _service = service;
        }

        private string GetUserId() => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;

        [HttpGet("report")]
        public async Task<IActionResult> GetReport([FromQuery] DateTime? from, [FromQuery] DateTime? to)
            => Ok(await _service.GetReportAsync(ToUtc(from), ToUtc(to)));

        [HttpGet("users")]
        public async Task<IActionResult> GetUsers(
            [FromQuery] DateTime? from, [FromQuery] DateTime? to,
            [FromQuery] string? source, [FromQuery] string? campaign)
            => Ok(await _service.GetUsersAsync(ToUtc(from), ToUtc(to), source, campaign));

        [HttpPut("users/{userId}")]
        public async Task<IActionResult> Update(string userId, [FromBody] UpdateAcquisitionDto dto)
        {
            var response = await _service.UpdateAsync(GetUserId(), userId, dto);
            if (response.Success) return Ok(response);
            return response.ErrorCode == "USER_NOT_FOUND" ? NotFound(response) : BadRequest(response);
        }

        [HttpGet("users/{userId}/history")]
        public async Task<IActionResult> GetHistory(string userId) => Ok(await _service.GetHistoryAsync(userId));

        /// <summary>Npgsql chỉ nhận DateTime Kind=Utc cho cột timestamptz.</summary>
        private static DateTime? ToUtc(DateTime? value) => value switch
        {
            null => null,
            { Kind: DateTimeKind.Utc } v => v,
            { Kind: DateTimeKind.Local } v => v.ToUniversalTime(),
            var v => DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)
        };
    }
}
