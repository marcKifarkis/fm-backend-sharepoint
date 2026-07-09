namespace DmsSharePointApi.Models
{
    public class User
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Oid { get; set; }
        public string Role { get; set; } = "User";

        public int? CommitteeId { get; set; }
        public Committee? Committee { get; set; }
    }
}
