/*var metaData = new JObject();
metaData["avatar"] = user.Clan.Avatar;
metaData["uniqueId"] = user.Clan.UniqueId;
metaData["name"] = user.Clan.Name;
var access = user.Clan.GetUserAccess(user);
if (access == ClanUserAccess.Owner)
{
    metaData["ownerNickname"] = user.Nickname;
}
CustomLeaderboardManager.IncValue("clanwar", user.Clan.Id, score, metaData.ToString());*/





/*CustomLeaderboardManager.Get("clanwar", (CustomLeaderboard leaderboard) =>
{
leaderboard.TopList(50, (rowsResult) =>
{
var result = new JObject();
var rowJArray = new JArray();
int rank = 1;
foreach (var lRow in rowsResult)
{
    JObject metaData = null;
    try
    {
        metaData = JObject.Parse(lRow.metaData);
    }
    catch
    {
        metaData = new JObject();
    }
    var rowObject = new JObject();
        var clanInfo = new JObject();
        clanInfo["Name"] = metaData["name"];
        clanInfo["UniqueId"] = metaData["uniqueId"];
        clanInfo["ClanId"] = lRow.entityId;
        clanInfo["AvatarFlexData"] = metaData["avatar"];
        clanInfo["MemberAccess"] = "User";
        clanInfo["TotalResourceValue"] = 0;
        rowObject["Rank"] = rank;
        rowObject["Delta"] = lRow.deltaRank;
        rowObject["Score"] = (int)lRow.score;
        rowObject["ClanInfo"] = clanInfo;
        rowObject["Resource"] = "-";
        rowJArray.Add(rowObject);
        rank++;
    }
    result["rows"] = rowJArray;
    response.Echo(result);
});
});*/