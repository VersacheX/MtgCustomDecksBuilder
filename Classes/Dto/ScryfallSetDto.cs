using Persistence.Schema;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BObj.Dto
{
    public class ScryfallSetDto
    {
        public string? ScryfallId { get; set; }
        public string? Name { get; set; }
        public string? Code { get; set; }
        public string? Block { get; set; }
        public string? Type { get; set; }
        public bool? OnlineOnly { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public ScryfallSetDto (ScryfallMtgSet set)
        {
            ScryfallId = set.Id.ToString();
            Name = set.Name;
            Code = set.Code;
            Block = set.Block;
            Type = set.SetType;
            OnlineOnly = set.Digital;
            ReleaseDate = set.ReleasedAt;
        }
    }
}
