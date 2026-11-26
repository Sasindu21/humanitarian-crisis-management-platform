using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

public sealed class RequestEvidence
{
    public int Id { get; set; }
    public int EmergencyRequestId { get; set; }
    public EmergencyRequest EmergencyRequest { get; set; } = null!;
    [MaxLength(150)] public string FileName { get; set; } = "";
    [MaxLength(40)] public string ContentType { get; set; } = "";
    [MaxLength(64)] public string Sha256 { get; set; } = "";
    [MaxLength(300)] public string Caption { get; set; } = "";
    [MaxLength(450)] public string UploadedBy { get; set; } = "";
    public DateTimeOffset UploadedAt { get; set; }
    public int Size { get; set; }
    public byte[] Data { get; set; } = [];
}
