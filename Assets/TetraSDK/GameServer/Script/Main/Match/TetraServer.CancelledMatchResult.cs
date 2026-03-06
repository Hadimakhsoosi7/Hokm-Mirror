using Newtonsoft.Json.Linq;

namespace Tetra
{
    public partial class TetraServer
    {
        public class CancelledMatchResult
        {
            public bool Success { get; set; }
            public string Error { get; set; }
            public static CancelledMatchResult Parse(JObject jo)
            {
                return new CancelledMatchResult() { Success = (bool)jo["Success"], Error = (string)jo["Error"] };
            }
        }
    }
}