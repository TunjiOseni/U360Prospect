namespace U360Prospect.Models;

public class ProspectUploadBatch
{
    public long BatchId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string UploadedBy { get; set; } = string.Empty;
    public DateTime UploadDate { get; set; }

    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int ExistingRows { get; set; }
    public int ErrorRows { get; set; }

    public string BatchStatus { get; set; } = string.Empty;
}
