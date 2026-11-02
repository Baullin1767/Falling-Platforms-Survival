using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using FallingPlatformsSurvival.Platform;
using UnityEngine;
using UnityEngine.SceneManagement;
using YG;

namespace FallingPlatformsSurvival.Integrations
{
    public sealed class YGLeaderboardAdapter : MonoBehaviour, ILeaderboardService, ILeaderboardStatus
    {
        private LeaderboardSession session;
        private GameManager game;
        private bool firstProfile;
        private int earlyBest;
        private string initialIdentity;
        private bool awaitingProfile = true, profileAuthorized;
        private string profileIdentity;
        public event Action Changed;
        public LeaderboardSyncState SyncState => session?.SyncState ?? LeaderboardSyncState.Waiting;
        public int ConfirmedBest => session?.ConfirmedBest ?? 0;
        public int ScopeGeneration => session?.Generation ?? 0;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void FPS_LeaderboardContext(string json);
        [DllImport("__Internal")] private static extern void FPS_LeaderboardRequest(string json);
#endif
        private void Awake()
        {
            var settings = IntegrationSettings.Current;
            session = new LeaderboardSession(settings != null ? settings.leaderboardName : "", () => Time.realtimeSinceStartupAsDouble, Dispatch);
            session.Changed += Notify;
            PlatformServices.Profile.Changed += ProfileChanged;
            SceneManager.sceneLoaded += SceneLoaded;
        }
        private void Start() { BindRun(); ProfileChanged(); }
        private void SceneLoaded(Scene scene, LoadSceneMode mode) => BindRun();
        private void BindRun()
        {
            if (game != null) game.CompetitiveRunEnded -= SubmitBest;
            game = FindFirstObjectByType<GameManager>();
            if (game != null) game.CompetitiveRunEnded += SubmitBest;
        }
        private void RefreshContext()
        {
            string id = YG2.isSDKEnabled ? YG2.player.id ?? "" : "";
            bool auth = YG2.isSDKEnabled && YG2.player.auth;
            bool ready = YG2.isSDKEnabled && PlatformServices.Profile.CanWrite && !awaitingProfile
                && profileIdentity == id && profileAuthorized == auth;
            session.SetContext(id, ready, auth);
#if UNITY_WEBGL && !UNITY_EDITOR
            FPS_LeaderboardContext(JsonUtility.ToJson(new Context { generation = session.Generation, identity = id, ready = ready, authorized = auth }));
#endif
            if (!ready) return;
            if (PlatformServices.Leaderboard == null) PlatformServices.Leaderboard = this;
            int best = Math.Max(PlatformServices.Profile.Snapshot.bestSurvivalMilliseconds, session.LocalBest);
            if (!firstProfile && (string.IsNullOrEmpty(initialIdentity) || initialIdentity == id)) best = Math.Max(best, earlyBest);
            firstProfile = true; earlyBest = 0;
            session.SubmitBest(best);
            if (best > PlatformServices.Profile.Snapshot.bestSurvivalMilliseconds) PlatformServices.Profile.RecordBest(best);
        }
        private void ProfileChanged()
        {
            if (PlatformServices.Profile.State == ProfileState.Loading) awaitingProfile = true;
            // Only a completed reload can bind a profile to another SDK identity.
            // Ordinary RecordBest/SelectSkin events must never rebind an old snapshot.
            if (awaitingProfile && PlatformServices.Profile.CanWrite && YG2.isSDKEnabled)
            {
                profileIdentity = YG2.player.id ?? ""; profileAuthorized = YG2.player.auth;
                awaitingProfile = false;
            }
            RefreshContext();
        }
        [Serializable] private sealed class Context { public int generation; public string identity; public bool ready, authorized; }
        public void SubmitBest(int milliseconds)
        {
            if (milliseconds <= 0) return;
            RefreshContext();
            if (!firstProfile) { initialIdentity ??= YG2.isSDKEnabled ? YG2.player.id : ""; earlyBest = Math.Max(earlyBest, milliseconds); }
            session.SubmitBest(milliseconds);
        }
        public void Load(Action<PlatformResult, IReadOnlyList<Platform.LeaderboardEntry>> callback) => session.Load(callback);
        private void Update()
        {
            if (YG2.isSDKEnabled && PlatformServices.Profile.CanWrite && !awaitingProfile
                && (profileIdentity != (YG2.player.id ?? "") || profileAuthorized != YG2.player.auth))
            {
                // Account change observed before the platform's next data event.
                // Revoke the old snapshot before reading the new account's cloud.
                YGFoundationBootstrap.BeginProfileReload();
#if Storage_yg
                YG.Insides.YGInsides.LoadProgress();
#endif
            }
            if (session.Identity != (YG2.isSDKEnabled ? YG2.player.id ?? "" : "") || session.Authorized != (YG2.isSDKEnabled && YG2.player.auth)) RefreshContext();
            session.Tick();
        }
        private void Dispatch(LeaderboardRequest request)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            FPS_LeaderboardRequest(JsonUtility.ToJson(request));
#elif UNITY_EDITOR
            StartCoroutine(EditorRequest(request));
#else
            session.Complete(Reply(request, false));
#endif
        }
        private static LeaderboardReply Reply(LeaderboardRequest request, bool ok) => new LeaderboardReply {
            request = request.request, generation = request.generation, identity = request.identity, board = request.board, action = request.action, ok = ok
        };
#if UNITY_EDITOR
        // Explicit local simulation; never presented as a real server acknowledgement.
        private readonly Dictionary<string, int> editorScores = new Dictionary<string, int>();
        private IEnumerator EditorRequest(LeaderboardRequest request)
        {
            yield return new WaitForSecondsRealtime(.1f);
            var reply = Reply(request, session.Ready && session.Generation == request.generation && YG2.infoYG.Leaderboards.enable);
            if (reply.ok)
            {
                if (request.action == "submit")
                {
                    editorScores.TryGetValue(request.identity, out int previous);
                    foreach (var lb in YG2.infoYG.Leaderboards.listLBSim)
                        if (lb != null && lb.technoName == request.board && lb.players != null)
                            foreach (var entry in lb.players)
                                if (entry != null && entry.uniqueID == request.identity) previous = Math.Max(previous, entry.score);
                    reply.score = Math.Max(previous, request.score);
                    if (reply.score > 0) editorScores[request.identity] = reply.score;
                }
                else
                {
                    var entries = new List<Platform.LeaderboardEntry>();
                    foreach (var lb in YG2.infoYG.Leaderboards.listLBSim)
                        if (lb != null && lb.technoName == request.board && lb.players != null)
                            foreach (var entry in lb.players)
                                if (entry != null && entry.score >= 0 && entry.name != InfoYG.NO_DATA)
                                    entries.Add(new Platform.LeaderboardEntry { PlayerId = entry.uniqueID, DisplayName = entry.name, ScoreMilliseconds = entry.score });
                    if (request.identity != "" && editorScores.TryGetValue(request.identity, out int own))
                    {
                        entries.RemoveAll(e => e.PlayerId == request.identity);
                        entries.Add(new Platform.LeaderboardEntry { PlayerId = request.identity, DisplayName = YG2.player.name, ScoreMilliseconds = own });
                    }
                    entries.Sort((a, b) => b.ScoreMilliseconds.CompareTo(a.ScoreMilliseconds));
                    for (int i = 0; i < entries.Count; i++) entries[i].Rank = i + 1;
                    reply.entries = entries.ToArray();
                }
            }
            session.Complete(reply);
        }
#endif
        public void LeaderboardResponse(string json)
        {
            try { session.Complete(JsonUtility.FromJson<LeaderboardReply>(json)); }
            catch (ArgumentException) { Debug.LogWarning("Invalid leaderboard response; pending request remains protected."); }
        }
        private void Notify()
        {
            if (session.ConfirmedBest > PlatformServices.Profile.Snapshot.bestSurvivalMilliseconds && session.Ready)
                PlatformServices.Profile.RecordBest(session.ConfirmedBest);
            Changed?.Invoke();
        }
        private void OnDestroy()
        {
            if (game != null) game.CompetitiveRunEnded -= SubmitBest;
            SceneManager.sceneLoaded -= SceneLoaded;
            PlatformServices.Profile.Changed -= ProfileChanged;
            if (ReferenceEquals(PlatformServices.Leaderboard, this)) PlatformServices.Leaderboard = null;
        }
    }
}
