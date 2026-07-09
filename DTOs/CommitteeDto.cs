namespace DmsSharePointApi.DTOs
{
    public class CommitteeDto
    {
        public int CommitteeId { get; set; }
        public string CommitteeName { get; set; } = "";
        public string? Description { get; set; }
        public int? ParentCommitteeId { get; set; }
        public int SortOrder { get; set; }
        public string? IconKey { get; set; }
        public string? ColorHex { get; set; }
        public bool IsActive { get; set; }
    }
}
