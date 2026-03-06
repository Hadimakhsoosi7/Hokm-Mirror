using System.Collections.Generic;
using System.Linq;
using Tetra.Data;

namespace Tetra
{
    [System.Serializable()]
    public class SessionTeam
    {
        public int TeamId { get; set; }

        public GameSessionBase GameSessionBase { get; set; }
        public FlexData ClientFlexData { get; set; }
        public List<SessionMember> Members
        {
            get { return GameSessionBase.Members.Where(i => i.TeamId.Equals(TeamId)).ToList(); }
        }
    }


}
