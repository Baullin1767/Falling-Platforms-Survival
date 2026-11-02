mergeInto(LibraryManager.library, {
    FPS_LeaderboardContext: function(json) { FPSLeaderboard.setContext(UTF8ToString(json)); },
    FPS_LeaderboardRequest: function(json) { FPSLeaderboard.request(UTF8ToString(json)); }
});
