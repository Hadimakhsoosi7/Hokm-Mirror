namespace Tetra
{
    // GameSessionBase is partial in TetraSDK; this extension stays under _Scripts so no SDK file changes.
    public partial class GameSessionBase
    {
        /// <summary>
        /// Starts the fixed-step clock now. GameSessionBase.Start normally does this, but an offline
        /// sandbox session skips Start so it never binds a server session.
        /// </summary>
        protected void ResetSandboxClock()
        {
            lastUpdated = UnityEngine.Time.time;
        }
    }
}
