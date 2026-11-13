
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Route("api/crisis-reports")]
public class CrisisReportsController : ControllerBase
{
    private static readonly ConcurrentDictionary<int, CrisisReport>
        Reports = new();

    private static int _lastId = 0;

    // GET: api/crisis-reports
    [HttpGet]
    public ActionResult<IEnumerable<CrisisReport>> GetAll()
    {
        return Ok(Reports.Values.OrderBy(r => r.Id).ToList());
    }

    // GET: api/crisis-reports/1
    [HttpGet("{id:int}")]
    public ActionResult<CrisisReport> GetById(int id)
    {
        if (!Reports.TryGetValue(id, out var report))
        {
            return NotFound(new
            {
                message = "Crisis report not found."
            });
        }

        return Ok(report);
    }

    // POST: api/crisis-reports
    [HttpPost]
    public ActionResult<CrisisReport> Create(
        [FromBody] CreateCrisisReportRequest request)
    {
        var report = new CrisisReport
        {
            Id = Interlocked.Increment(ref _lastId),
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Location = request.Location.Trim(),
            CrisisType = request.CrisisType.Trim(),
            Severity = request.Severity,
            Status = "Pending",
            AffectedPeople = request.AffectedPeople,
            ReportedAt = DateTime.UtcNow
        };

        Reports[report.Id] = report;

        return CreatedAtAction(
            nameof(GetById),
            new { id = report.Id },
            report
        );
    }

    // PUT: api/crisis-reports/1
    [HttpPut("{id:int}")]
    public ActionResult<CrisisReport> Update(
        int id,
        [FromBody] CreateCrisisReportRequest request)
    {
        while (true)
        {
            if (!Reports.TryGetValue(id, out var existing))
            {
                return NotFound(new
                {
                    message = "Crisis report not found."
                });
            }

            var updated = new CrisisReport
            {
                Id = existing.Id,
                Title = request.Title.Trim(),
                Description = request.Description.Trim(),
                Location = request.Location.Trim(),
                CrisisType = request.CrisisType.Trim(),
                Severity = request.Severity,
                AffectedPeople = request.AffectedPeople,
                Status = existing.Status,
                ReportedAt = existing.ReportedAt
            };

            if (Reports.TryUpdate(id, updated, existing))
            {
                return Ok(updated);
            }
        }
    }

    // DELETE: api/crisis-reports/1
    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        if (!Reports.TryRemove(id, out _))
        {
            return NotFound(new
            {
                message = "Crisis report not found."
            });
        }

        return NoContent();
    }
}

// Request DTO for creating and updating crisis reports
public class CreateCrisisReportRequest
{
    [Required]
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Location { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string CrisisType { get; set; } = string.Empty;

    [Required]
    [RegularExpression("^(Low|Medium|High|Critical)$")]
    public string Severity { get; set; } = "Medium";

    [Range(0, int.MaxValue)]
    public int AffectedPeople { get; set; }
}
