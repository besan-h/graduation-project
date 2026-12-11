namespace AnnualR.Models;

public enum EditRequestStatus { Pending, Approved, Rejected }

// The head of department asks the admin for permission to edit a PLO again.
public class PloEditRequest
{
    public int RequestId { get; set; }
    public int PloId { get; set; }
    public int RequestedByUserId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public EditRequestStatus Status { get; set; } = EditRequestStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // An approved request allows exactly one more edit, then it is used up.
    public bool Used { get; set; }
}
