using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;

namespace HumanitarianCrisis.Api.Operations;

internal static class CaseNotices
{
    public static void Add(ApplicationDbContext db, EmergencyRequest request, string message)
    {
        if (request.RequesterUserId is not { Length: > 0 } userId)
            return;

        db.CaseNotifications.Add(new CaseNotification
        {
            EmergencyRequestId = request.Id,
            UserId = userId,
            Message = message,
            CreatedAt = DateTimeOffset.UtcNow
        });
    }
}
