namespace DmsSharePointApi.Models
{
    public class Committee
    {
        public int CommitteeId { get; set; }
        public string? CommitteeName { get; set; }
        public string? Description { get; set; }
        public int? ParentCommitteeId { get; set; }
        public int SortOrder { get; set; }
        public string? IconKey { get; set; }
        public string? ColorHex { get; set; }
        public bool IsActive { get; set; } = true;

        public Committee? ParentCommittee { get; set; }
        public ICollection<Committee>? SubCommittees { get; set; }
        public ICollection<User>? Users { get; set; }
    }
}
