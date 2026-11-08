        // Clan weekly leaderboard: a failure here must never affect the match reward.
        try { var clanWeekly = user.GetEntity("ClanWeeklyLeaderboard", "Manager"); if(clanWeekly != null) clanWeekly.Invoke("RecordMatchScore", new object[]{user, gachaRewardSessionId, trophyDelta}); } catch(Exception e) { Debug.Log("ClanWeekly record failed: "+e.Message); }
