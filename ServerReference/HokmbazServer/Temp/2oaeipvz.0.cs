using System;
                    using System.Linq;
                    using System.Collections.Generic;
                    using TetraEngine.Runtime;
                    using TetraEngine.Data;
                    using Newtonsoft.Json.Linq;
                    namespace RuntimeCode
                    {
                    #line 1 "FriendCode"
public class FriendActivity : RuntimeBridge
{
	//Friend request
	public void OnSentFriendRequest(User requester, User target)
	{
	}
	public void OnAcceptFriendRequest(User accepter, User target)
	{
	}
	public void OnRemoveFriend(User remover, User target)
	{
	}
	public void OnRejectFriendRequest(User rejecter, User target)
	{	
	}

	public void OnBlockFriend(User blocker, User target)
	{
	}

	public void OnUnBlockFriend(User unBlocker , User target)
	{
	}
	
			
	///Game request
	public void OnSentGameRequest(User requester, User target)
	{
		
	}
	public void OnAcceptGameRequest(User accepter, User target)
	{
	}
	public void OnCancellGameRequest(User canceller, User target)
	{
	}
	public void OnRejectGameRequest(User rejecter, User target)
	{	
	}
	
}
}