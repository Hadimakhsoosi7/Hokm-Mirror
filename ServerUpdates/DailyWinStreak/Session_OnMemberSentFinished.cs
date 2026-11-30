public void OnMemberSentFinished(TetraEngine.Runtime.GameSession session, TetraEngine.Runtime.SessionMember member)
{
    try
    {
        if (member == null || member.User == null || member.User.IsBot || member.IsGiveup) return;
        var manager = member.User.GetEntity("DailyWinStreak", "Manager");
        if (manager != null) manager.Invoke("ObserveFinish", new object[] { session, member });
    }
    catch (System.Exception exception)
    {
        TetraEngine.Runtime.Debug.Log("Daily win streak settlement failed: " + exception.Message);
    }
}
