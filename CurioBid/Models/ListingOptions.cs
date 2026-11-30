using Microsoft.AspNetCore.Mvc.Rendering;

namespace CurioBid.Models
{
    public static class ListingOptions
    {
        public static readonly string[] EvidenceTypes =
        {
            "Obverse/Reverse + Date Code Video",
            "360° Seamless Rotation Video",
            "Stamp & Macro Surface Details Video"
        };

        public static IEnumerable<SelectListItem> EvidenceTypeItems =>
            EvidenceTypes.Select(e => new SelectListItem(e, e));
    }
}