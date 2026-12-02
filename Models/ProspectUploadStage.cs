
namespace U360Prospect.Models;

public class ProspectUploadStage
{
    public long StageId { get; set; }
    public long BatchId { get; set; }

    public string Country { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public string ProspectName { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public string ProspectType { get; set; } = string.Empty;

    public string? Industry { get; set; }
    public string? Address { get; set; }
    public string? State { get; set; }
    public string? Region { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Remarks { get; set; }

    public string ValidationStatus { get; set; } = "PENDING";
    public string? ValidationMessage { get; set; }

    public string? MatchedAccountName { get; set; }
    public string? MatchedCustomerId { get; set; }

    public string? ProspectId { get; set; }
    public DateTime? TransferDate { get; set; }

    public string? BranchId { get; set; }
    public string? Funded { get; set; }
    public string? MarketedBy { get; set; }
    public DateTime? MarketedDate { get; set; }
    public string AcquisitionStatus { get; set; } = "New";
}
