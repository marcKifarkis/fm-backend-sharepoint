namespace DmsSharePointApi.DTOs
{
    public class LoginResponse
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Oid { get; set; }
        public string Role { get; set; } = "User";
    }
}
