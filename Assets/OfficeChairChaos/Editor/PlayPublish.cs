using System;
using System.IO;
using System.Reflection;
using Unity.Play.Publisher.Editor;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// One call from build to a fresh Unity Play link: <c>PlayPublish.BuildAndPublish()</c> (or the Tools menu).
    /// It returns immediately and runs as a small state machine on EditorApplication.update; progress goes to the
    /// console as "[OCC PLAY] ..." and to Logs/play_publish_status.txt, and the final link to Logs/play_url.txt and the
    /// console as "[OCC PLAY URL] https://play.unity.com/...".
    ///
    /// How the WebGL Publisher package (com.unity.connect.share 4.2.4) works, read from its source, and what this relies on:
    ///  - PublisherBuildProcessor.OnPostprocessBuild runs after EVERY successful WebGL build. It records the folder,
    ///    dispatches BuildFinishAction to the open PublisherWindow (none open = nothing happens), writes
    ///    ProjectVersion.txt + GUID.txt into the build, then an editor coroutine writes dependencies.txt and calls
    ///    window.OnBuildCompleted(), which auto-publishes when the "autoPublish" setting is on (it is, in
    ///    ProjectSettings/Packages/com.unity.connect.share/Settings.json). So the window must be open BEFORE the build.
    ///  - Publishing zips the whole build folder synchronously (connectwebgl.zip next to Assets, 200 MB limit), then
    ///    uploads it (state Upload), then polls the server (state Process) every 1.5 s. When progress hits 100 the
    ///    reducer stores the URL and goes back to Idle; the window shows its Success tab and opens the link.
    ///  - Title: the game is named after the build folder (text after the last '/'), hence Builds/Office Chair Chaos.
    ///    No description is needed. The server's projectId is saved in &lt;project&gt;/webgl_sharing and sent with every
    ///    upload, so re-publishing updates the same Unity Play game instead of creating a new one.
    ///  - You must be signed in to a Unity account in the editor. Signed out = state Login, and an upload started then
    ///    just waits for a login and never resumes, so this checks first and stops with a clear message.
    ///  - The URL lives in the window's state and is cleared when the window closes, so keep it open until done.
    /// Domain reloads (another agent saving a script, a platform switch) would kill an in-flight upload, so the stage
    /// is kept in SessionState and resumed by [InitializeOnLoadMethod], and assembly reloads are locked while the
    /// upload runs.
    /// </summary>
    public static class PlayPublish
    {
        /// <summary>Build folder for published builds; its name becomes the Unity Play title.</summary>
        public const string BuildDir = "Builds/Office Chair Chaos";
        const string UrlFile = "Logs/play_url.txt";
        const string StatusFile = "Logs/play_publish_status.txt";
        const string PublisherSettingsDir = "ProjectSettings/Packages/com.unity.connect.share";

        // Timeouts (seconds of editor time).
        const double WindowReadyTimeout = 20;
        const double AutoPublishGrace = 30;      // after the build, wait this long (marker present) for auto-publish
        const double FinalizeTimeout = 90;       // dependencies.txt never appeared: publish ourselves anyway
        const double IdleAfterActiveFail = 12;   // was uploading, now Idle with no URL = cancelled / server error
        const double UrlWithoutIdleAccept = 60;  // URL arrived but the state never went Idle: take it anyway
        const double UploadTimeout = 45 * 60;
        // The package's progress poll can die silently (a network/HTTP error only logs + aborts; a server "error"
        // response just stops polling), leaving the state in Process forever with no errorMsg. Re-query once, then fail.
        const double ProcessRequery = 4 * 60;
        const double ProcessStallFail = 10 * 60;
        const int MaxBuildRetries = 3;
        const string SmokeFile = "Logs/play_smoke_test.txt";

        enum Stage { None = 0, SwitchTarget = 1, OpenWindow = 2, Build = 3, WaitPublish = 4 }

        // SessionState keys (survive domain reloads, cleared when the editor quits).
        const string KStage = "OCC.PlayPublish.stage";
        const string KStageStart = "OCC.PlayPublish.stageStart";
        const string KSkipBuild = "OCC.PlayPublish.skipBuild";
        const string KRetries = "OCC.PlayPublish.retries";
        const string KSawActive = "OCC.PlayPublish.sawActive";
        const string KDispatched = "OCC.PlayPublish.dispatched";
        const string KMarkT = "OCC.PlayPublish.markT";
        const string KUrlSeenT = "OCC.PlayPublish.urlSeenT";
        const string KResumeKick = "OCC.PlayPublish.resumeKick";
        const string KProcessT = "OCC.PlayPublish.processT";
        const string KProcessRequeried = "OCC.PlayPublish.processRequeried";

        /// <summary>Last status line ("building", "uploading 40%", "done: url", "FAILED: ...").</summary>
        public static string Status { get; private set; } = "idle";
        /// <summary>URL of the last successful publish in this editor session ("" if none).</summary>
        public static string LastUrl { get; private set; } = "";
        public static bool Busy => CurrentStage != Stage.None;

        static bool ticking, reloadLocked, buildScheduled, resumedAfterReload;
        static double nextTick;
        static string lastLoggedStatus = "";

        static Stage CurrentStage => (Stage)SessionState.GetInt(KStage, 0);
        static double Now => EditorApplication.timeSinceStartup;
        static double StageAge => Now - SessionState.GetFloat(KStageStart, (float)Now);

        // ------------------------------------------------------------------ entry points

        [MenuItem("Tools/Office Chair Chaos/Build + Publish to Unity Play")]
        public static void BuildAndPublish() { Begin(false); }

        /// <summary>Re-upload the last PlayPublish build without rebuilding (e.g. after a network error).</summary>
        [MenuItem("Tools/Office Chair Chaos/Publish last Play build (no rebuild)")]
        public static void PublishLastBuild()
        {
            if (!PublisherUtils.BuildIsValid(BuildTools.FullPath(BuildDir)) || !File.Exists(Path.Combine(BuildTools.FullPath(BuildDir), "index.html")))
            {
                Fail($"no valid build in {BuildDir}; run Build + Publish instead");
                return;
            }
            Begin(true);
        }

        [MenuItem("Tools/Office Chair Chaos/Cancel Unity Play publish")]
        public static void Cancel()
        {
            if (!Busy) { Debug.Log("[OCC PLAY] nothing to cancel"); return; }
            var w = PublisherWindow.FindInstance();
            if (w != null && CurrentStage == Stage.WaitPublish) w.Dispatch(new StopUploadAction());
            Fail("cancelled by user");
        }

        static void Begin(bool skipBuild)
        {
            if (Busy) { Debug.LogWarning("[OCC PLAY] a publish is already running: " + Status); return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Fail("exit Play mode first (a player build can't run in Play mode)"); return; }
            // Never publish Unity's Default 960x600 page over the live game: that is exactly the "smooshed" link.
            if (!skipBuild && !BuildTools.HasOccTemplate()) { Fail(MissingTemplateMsg); return; }
            if (skipBuild && !BuiltWithOccPage(BuildTools.FullPath(BuildDir), out string why)) { Fail(why); return; }

            try { if (File.Exists(Abs(UrlFile))) File.Delete(Abs(UrlFile)); } catch (Exception) { /* a stale file just gets overwritten later */ }
            SessionState.SetBool(KSkipBuild, skipBuild);
            SessionState.SetInt(KRetries, 0);
            SessionState.SetBool(KSawActive, false);
            SessionState.SetBool(KDispatched, false);
            SessionState.SetFloat(KMarkT, 0f);
            SessionState.SetFloat(KUrlSeenT, 0f);
            SessionState.SetBool(KResumeKick, false);
            SessionState.SetFloat(KProcessT, 0f);
            SessionState.SetBool(KProcessRequeried, false);
            resumedAfterReload = false;
            buildScheduled = false;
            SetStage(skipBuild ? Stage.OpenWindow : Stage.SwitchTarget);
            SetStatus(skipBuild ? "publishing the existing build in " + BuildDir : "starting: switch to WebGL, open the publisher, build, upload");
            StartTicking();
        }

        [InitializeOnLoadMethod]
        static void ResumeAfterReload()
        {
            if (CurrentStage == Stage.None) return;
            // Only a reload that hit WHILE the package was uploading/processing killed its request. The routine
            // reloads before that (our own WebGL platform switch, another agent saving a script during the build)
            // must not re-dispatch PublishStartAction later, or the normal auto-publish gets uploaded twice.
            resumedAfterReload = CurrentStage == Stage.WaitPublish;
            buildScheduled = false;
            Debug.Log($"[OCC PLAY] resuming after a domain reload at stage {CurrentStage}");
            // Defer: the publisher window's own OnEnable/store restore runs during the same reload.
            EditorApplication.delayCall += StartTicking;
        }

        static void StartTicking()
        {
            if (ticking) return;
            ticking = true;
            nextTick = 0;
            EditorApplication.update += Tick;
        }

        static void StopTicking()
        {
            ticking = false;
            EditorApplication.update -= Tick;
        }

        // ------------------------------------------------------------------ state machine

        static void Tick()
        {
            if (Now < nextTick) return;
            nextTick = Now + 0.25;
            try
            {
                switch (CurrentStage)
                {
                    case Stage.None: StopTicking(); break;
                    case Stage.SwitchTarget: TickSwitchTarget(); break;
                    case Stage.OpenWindow: TickOpenWindow(); break;
                    case Stage.Build: TickBuild(); break;
                    case Stage.WaitPublish: TickWaitPublish(); break;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail("unexpected error: " + e.Message);
            }
        }

        static void TickSwitchTarget()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                SetStatus("switching the active platform to WebGL (scripts recompile; this resumes by itself)");
                // Switch up front so the recompile/domain reload happens before the build, not in the middle of the
                // upload. Stage is advanced first: if the switch reloads the domain, ResumeAfterReload carries on.
                SetStage(Stage.OpenWindow);
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                    Debug.LogWarning("[OCC PLAY] could not switch the active platform to WebGL; BuildPlayer will switch during the build.");
                return;
            }
            SetStage(Stage.OpenWindow);
        }

        static void TickOpenWindow()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var w = PublisherWindow.FindInstance();
            if (w == null)
            {
                SetStatus("opening the WebGL Publisher window (Publish > WebGL Project)");
                w = PublisherWindow.OpenWindow();
                SetStage(Stage.OpenWindow); // restart the readiness timer
                return;
            }
            // The window finishes its setup 0.5 s after OnEnable (and only then reports a missing login).
            if (w.IsWaitingForLocalizationToBeReady && StageAge < WindowReadyTimeout) return;

            if (PublisherUtils.GetCurrentPublisherState(w) == PublisherState.Login)
            {
                Fail("not signed in to a Unity account: sign in (account menu, top right of the editor) and run Build + Publish again");
                return;
            }
            if (string.IsNullOrEmpty(CloudProjectSettings.userId))
                Debug.LogWarning("[OCC PLAY] CloudProjectSettings.userId is empty; if the upload stalls, sign in to your Unity account.");

            // Clear the previous URL / error so only this run's result counts. Keeps buildOutputDir and GUID.
            w.Dispatch(new DestroyAction());

            if (SessionState.GetBool(KSkipBuild, false))
            {
                EnterWaitPublish();
                DispatchPublish(w, "re-uploading the existing build");
                return;
            }
            SetStage(Stage.Build);
        }

        static void TickBuild()
        {
            if (buildScheduled) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Fail("Play mode was entered before the build started"); return; }
            if (PublisherWindow.FindInstance() == null) { SetStage(Stage.OpenWindow); return; }

            if (!BuildTools.HasOccTemplate()) { Fail(MissingTemplateMsg); return; }

            buildScheduled = true;
            SetStatus($"building WebGL into {BuildDir} (the editor is busy for several minutes)");
            // delayCall, not straight from update: BuildPlayer refuses to start "inside the player loop".
            EditorApplication.delayCall += RunBuild;
        }

        static void RunBuild()
        {
            // dependencies.txt is the package's "build finalized" marker (written right before auto-publish fires);
            // a stale one from the previous build would make the fallback publish too early and upload twice.
            try
            {
                string marker = Path.Combine(BuildTools.FullPath(BuildDir), "dependencies.txt");
                if (File.Exists(marker)) File.Delete(marker);
            }
            catch (Exception) { }

            // Checked again right before the build: the folder could have been moved/renamed since Begin. Fails
            // before anything is built, so the publisher window never sees a Default-template build to auto-upload.
            if (!BuildTools.HasOccTemplate()) { buildScheduled = false; Fail(MissingTemplateMsg); return; }

            BuildReport report = BuildTools.BuildWebGL(BuildDir);
            buildScheduled = false;
            if (CurrentStage != Stage.Build) return; // cancelled while building

            bool ok = report != null && report.summary.result == BuildResult.Succeeded;
            if (!ok)
            {
                int retries = SessionState.GetInt(KRetries, 0);
                if (BuildTools.FailedInsidePlayerLoop(report) && retries < MaxBuildRetries)
                {
                    SessionState.SetInt(KRetries, retries + 1);
                    nextTick = Now + 2.0; // try again in a moment
                    SetStatus($"build refused inside the player loop; retry {retries + 1}/{MaxBuildRetries}");
                    return;
                }
                Fail("build failed: " + BuildTools.LastReport);
                return;
            }
            // Belt and braces: the build really used the OCC page. If not, fail instead of shipping the old squashed
            // page. The package's auto-publish fires a few frames later from an editor coroutine via
            // PublisherWindow.FindInstance()?.OnBuildCompleted(...), so closing the window is what actually stops it.
            if (!BuiltWithOccPage(BuildTools.FullPath(BuildDir), out string pageWhy))
            {
                var w = PublisherWindow.FindInstance();
                if (w != null) { w.Dispatch(new StopUploadAction()); w.Close(); }
                Fail(pageWhy + " (closed the WebGL Publisher window so the package's auto-publish cannot upload it)");
                return;
            }
            EnterWaitPublish();
            SetStatus("build done; waiting for the publisher to zip and upload (auto-publish)");
        }

        static void EnterWaitPublish()
        {
            SetStage(Stage.WaitPublish);
            SessionState.SetFloat(KMarkT, (float)Now);
            SessionState.SetFloat(KProcessT, 0f);
            SessionState.SetBool(KProcessRequeried, false);
            // Reaching WaitPublish normally means the package's own auto-publish is the one upload; never "resume" it.
            resumedAfterReload = false;
            SessionState.SetBool(KResumeKick, false);
            LockReload();
        }

        static void TickWaitPublish()
        {
            LockReload(); // again after a resume: a reload drops our lock
            var w = PublisherWindow.FindInstance();
            if (w == null) { Fail("the WebGL Publisher window was closed before the upload finished (its URL is lost with it)"); return; }
            if (w.IsWaitingForLocalizationToBeReady) return; // just reopened after a reload

            if (TryGetPublisherError(w, out string error)) { Fail("publisher error: " + error); return; }

            PublisherState step = PublisherUtils.GetCurrentPublisherState(w);
            string url = PublisherUtils.GetUrlOfLastPublishedBuild(w);

            if (step == PublisherState.Login) { Fail("signed out during the upload: sign in and use 'Publish last Play build'"); return; }

            if (!string.IsNullOrEmpty(url))
            {
                float seen = SessionState.GetFloat(KUrlSeenT, 0f);
                if (seen <= 0f) { seen = (float)Now; SessionState.SetFloat(KUrlSeenT, seen); }
                if (step == PublisherState.Idle || Now - seen > UrlWithoutIdleAccept) { Succeed(url); return; }
            }

            if (resumedAfterReload && !SessionState.GetBool(KResumeKick, false))
            {
                // The package's upload request / progress coroutine died with the old domain. Its store state was saved
                // to SessionState, so restart from where it was: re-poll processing, or re-upload.
                SessionState.SetBool(KResumeKick, true);
                if (step == PublisherState.Process) { w.Dispatch(new QueryProgressAction()); SetStatus("resumed: polling Unity Play processing again"); return; }
                if (step == PublisherState.Upload || step == PublisherState.Zip) { DispatchPublish(w, "resumed: the upload was cut by a reload, uploading again"); return; }
            }

            switch (step)
            {
                case PublisherState.Zip: MarkActive(); SetStatus("zipping the build"); return;
                case PublisherState.Upload: MarkActive(); SetStatus("uploading to Unity Play"); break;
                case PublisherState.Process:
                    MarkActive();
                    SetStatus("Unity Play is processing the upload");
                    if (TickProcessStall(w)) return;
                    break;
            }
            if (step != PublisherState.Process) SessionState.SetFloat(KProcessT, 0f);

            double sinceMark = Now - SessionState.GetFloat(KMarkT, (float)Now);
            if (step == PublisherState.Idle && string.IsNullOrEmpty(url))
            {
                if (SessionState.GetBool(KSawActive, false))
                {
                    if (sinceMark > IdleAfterActiveFail) Fail("the upload stopped without a URL (cancelled, or a server error: see the console)");
                    return;
                }
                if (!SessionState.GetBool(KDispatched, false))
                {
                    // Auto-publish fires from the package's finalize coroutine right after it writes dependencies.txt.
                    bool finalized = File.Exists(Path.Combine(BuildTools.FullPath(BuildDir), "dependencies.txt"));
                    if (!AutoPublishOn() && finalized) { DispatchPublish(w, "auto-publish is off; publishing the build"); return; }
                    if (finalized && sinceMark > AutoPublishGrace) { DispatchPublish(w, "auto-publish did not start; publishing the build"); return; }
                    if (sinceMark > FinalizeTimeout) { DispatchPublish(w, "the publisher never finalized the build; publishing it anyway"); return; }
                    SetStatus("waiting for the publisher to pick up the build");
                    return;
                }
                // We dispatched ourselves: ZipAndPublish runs synchronously, so still Idle here means it bailed.
                if (sinceMark > IdleAfterActiveFail) Fail("the publisher did not start the upload (build folder invalid?)");
                return;
            }

            if (StageAge > UploadTimeout) Fail($"timed out after {UploadTimeout / 60:0} minutes in state {step}");
        }

        /// <summary>Process-stage watchdog. Returns true when it failed the run (caller stops this tick).</summary>
        static bool TickProcessStall(PublisherWindow w)
        {
            float since = SessionState.GetFloat(KProcessT, 0f);
            if (since <= 0f) { SessionState.SetFloat(KProcessT, (float)Now); return false; }
            double age = Now - since;
            if (age > ProcessRequery && !SessionState.GetBool(KProcessRequeried, false))
            {
                // One extra poll: if the package's 1.5 s polling chain died (network blip), this restarts it.
                SessionState.SetBool(KProcessRequeried, true);
                SetStatus($"Unity Play processing has taken {age / 60:0} min; polling its progress again");
                w.Dispatch(new QueryProgressAction());
                return false;
            }
            if (age > ProcessStallFail)
            {
                Fail($"Unity Play processing stalled for {age / 60:0} minutes with no link (the progress poll hit a network/HTTP error or the server rejected the build: see the console). Try 'Publish last Play build (no rebuild)'.");
                return true;
            }
            return false;
        }

        static void MarkActive()
        {
            if (!SessionState.GetBool(KSawActive, false)) SessionState.SetBool(KSawActive, true);
            SessionState.SetFloat(KMarkT, (float)Now); // "since mark" now measures time since the last active state
        }

        static void DispatchPublish(PublisherWindow w, string why)
        {
            string path = BuildTools.FullPath(BuildDir);
            string title = path.Substring(path.LastIndexOf('/') + 1); // same rule as the package's auto-publish
            SessionState.SetBool(KDispatched, true);
            SessionState.SetFloat(KMarkT, (float)Now);
            SetStatus(why);
            w.Dispatch(new PublishStartAction { title = title, buildPath = path });
        }

        // ------------------------------------------------------------------ results

        static void Succeed(string url)
        {
            LastUrl = url;
            try
            {
                Directory.CreateDirectory(Abs("Logs"));
                File.WriteAllText(Abs(UrlFile), url + "\n");
                File.AppendAllText(Abs("Logs/build_report.txt"), DateTime.Now + " UNITY PLAY " + url + "\n");
            }
            catch (Exception e) { Debug.LogWarning("[OCC PLAY] could not write " + UrlFile + ": " + e.Message); }
            Debug.Log("[OCC PLAY URL] " + url);

            // The link is NOT verified yet: play.unity.com shows the build inside an iframe in its own page, and the
            // party QR is built from the iframe's location (party-host.js joinUrl), not from this URL.
            string checklist = SmokeChecklist(url);
            try { File.WriteAllText(Abs(SmokeFile), checklist); }
            catch (Exception e) { Debug.LogWarning("[OCC PLAY] could not write " + SmokeFile + ": " + e.Message); }
            Debug.LogWarning("[OCC PLAY] publish done, but this link is UNVERIFIED until the smoke test passes (also in " + SmokeFile + "):\n" + checklist);
            Finish("done (smoke test pending, see " + SmokeFile + "): " + url);
        }

        static string SmokeChecklist(string url)
        {
            return
                "Unity Play link: " + url + "\n" +
                "Published " + DateTime.Now + ". MANDATORY smoke test before handing this link to anyone:\n" +
                "1) Laptop browser: open the link. The game canvas fills the Unity Play frame with no 960x600 box, no\n" +
                "   cropping and no squashing. Resize the window: the canvas follows. Press fullscreen: it fills the screen.\n" +
                "2) Phone in landscape: open the same link. You get the JOIN A PARTY / PLAY ON THIS DEVICE card; PLAY fills\n" +
                "   the screen; portrait shows the rotate overlay.\n" +
                "3) Party: on the laptop start PARTY MODE, then scan the QR with a phone. The controller page loads (no\n" +
                "   70 MB game download), joins, shows the name/character picker, and the player appears in the lobby.\n" +
                "4) Record the DIRECT build URL: browser devtools > the game's <iframe src=...> (it is also the URL the QR\n" +
                "   encodes, without the #join=CODE part). Check that a phone on mobile data (not the same Wi-Fi) can open\n" +
                "   it. If it gives a cleaner full-window host page than play.unity.com, hand the user that link for hosting.\n" +
                "   If the iframe URL is NOT reachable from a phone, the QR is broken: W1 must build joinUrl from a\n" +
                "   configurable public base URL (party-host.js) instead of location.origin + location.pathname.\n";
        }

        static void Fail(string why)
        {
            Debug.LogError("[OCC PLAY] FAILED: " + why);
            Finish("FAILED: " + why);
        }

        static void Finish(string status)
        {
            SetStage(Stage.None);
            SetStatus(status);
            UnlockReload();
            StopTicking();
            buildScheduled = false;
            resumedAfterReload = false;
        }

        // ------------------------------------------------------------------ helpers

        static void SetStage(Stage s)
        {
            SessionState.SetInt(KStage, (int)s);
            SessionState.SetFloat(KStageStart, (float)Now);
        }

        static void SetStatus(string s)
        {
            Status = s;
            if (s == lastLoggedStatus) return; // the poll repeats the same line 4x a second
            lastLoggedStatus = s;
            if (!s.StartsWith("FAILED")) Debug.Log("[OCC PLAY] " + s);
            try
            {
                Directory.CreateDirectory(Abs("Logs"));
                File.WriteAllText(Abs(StatusFile), DateTime.Now.ToString("HH:mm:ss") + " " + s + "\n");
            }
            catch (Exception) { /* status file is a convenience only */ }
        }

        static void LockReload()
        {
            if (reloadLocked) return;
            EditorApplication.LockReloadAssemblies();
            reloadLocked = true;
        }

        static void UnlockReload()
        {
            if (!reloadLocked) return;
            reloadLocked = false;
            EditorApplication.UnlockReloadAssemblies();
        }

        /// <summary>The package's "Auto-publish after build" setting, read from its settings file (default on).</summary>
        static bool AutoPublishOn()
        {
            try
            {
                string dir = Abs(PublisherSettingsDir);
                if (!Directory.Exists(dir)) return true;
                foreach (var f in Directory.GetFiles(dir, "*.json"))
                {
                    string json = File.ReadAllText(f);
                    int i = json.IndexOf("\"autoPublish\"", StringComparison.Ordinal);
                    if (i < 0) continue;
                    int v = json.IndexOf("m_Value", i, StringComparison.Ordinal);
                    if (v < 0) continue;
                    int end = Math.Min(json.Length, v + 20);
                    return json.Substring(v, end - v).IndexOf("false", StringComparison.Ordinal) < 0;
                }
            }
            catch (Exception) { }
            return true;
        }

        /// <summary>True when the publisher holds an error (upload failed, build missing, zip too big...). The store is
        /// internal to the package, so it is read by reflection (editor only). If that ever fails, fall back to the
        /// window's Error tab, which is only refreshed while the window is visible.</summary>
        static bool TryGetPublisherError(PublisherWindow w, out string error)
        {
            error = null;
            try
            {
                var storeProp = typeof(PublisherWindow).GetProperty("Store", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (storeProp?.GetValue(w) is Store<AppState> store && store.state != null)
                {
                    error = store.state.errorMsg;
                    return !string.IsNullOrEmpty(error);
                }
            }
            catch (Exception) { }
            if (w.CurrentTab != PublisherWindow.TabError) return false;
            error = "see the WebGL Publisher window";
            return true;
        }

        static string MissingTemplateMsg =>
            BuildTools.OccTemplateIndexPath + " is missing: refusing to publish Unity's Default 960x600 template over the live Unity Play game";

        /// <summary>True when the build in <paramref name="dir"/> was made from the OCC template: its index.html loads
        /// party-host.js and that file was copied next to it. Unity's Default template has neither.</summary>
        static bool BuiltWithOccPage(string dir, out string why)
        {
            why = null;
            try
            {
                string index = Path.Combine(dir, "index.html");
                if (!File.Exists(index)) { why = $"no index.html in {BuildDir}; run Build + Publish instead"; return false; }
                if (File.ReadAllText(index).IndexOf("party-host.js", StringComparison.Ordinal) < 0 || !File.Exists(Path.Combine(dir, "party-host.js")))
                {
                    why = $"the build in {BuildDir} was not made from the OCC template (index.html has no party-host.js; template was {PlayerSettings.WebGL.template}): refusing to publish the Default 960x600 page";
                    return false;
                }
                return true;
            }
            catch (Exception e) { why = "could not check the built page: " + e.Message; return false; }
        }

        static string Abs(string projectRelative) => BuildTools.FullPath(projectRelative);
    }
}
