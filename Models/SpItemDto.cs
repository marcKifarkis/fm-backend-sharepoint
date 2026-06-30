using System;

namespace DmsSharePointApi.Models
{
    public class SpItemDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? WebUrl { get; set; }
        public bool IsFolder { get; set; }
        public long? Size { get; set; }
        public DateTimeOffset? CreatedDateTime { get; set; }
        public DateTimeOffset? LastModifiedDateTime { get; set; }
        public string? ParentReference { get; set; }
        public string? Extension { get; set; }
    }
}