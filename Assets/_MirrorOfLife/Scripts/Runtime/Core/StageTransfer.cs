using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife
{
    /// <summary>One destination-scoped handoff; the persistent iris owns the load timing.</summary>
    public static class StageTransfer
    {
        private static string destination;
        private static SessionState pending;
        public static bool HasPending { get { return pending != null; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            if (StageSceneTransition.CancelActive()) DiscardPending();
        }
        internal static void DiscardPending() { destination = null; pending = null; }
        public static bool CanLoad(string sceneName)
        {
            return !HasPending && StageSceneTransition.Active == null &&
                !string.IsNullOrWhiteSpace(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
        }
        public static bool TryLoad(GameSession source, string sceneName, SessionState nextState)
        {
            if (source == null || source.State == null || source.IsChangingScene || source.IsTransitioning ||
                source.MenuOpen || nextState == null || !CanLoad(sceneName)) return false;
            var copy = nextState.Clone();
            // A 2D goal reveals the next 2D actor, instead of cutting to the unrelated room camera.
            copy.Mode = source.State.Mode;
            destination = sceneName; pending = copy;
            try { StageSceneTransition.Begin(source, sceneName); }
            catch (Exception error)
            {
                Clear();
                source.EndSceneChange();
                Debug.LogWarning("Could not start scene transition: " + error.Message);
                return false;
            }
            return true;
        }
        internal static AsyncOperation LoadCovered(GameSession source)
        {
            if (pending == null || source == null || !Application.CanStreamedLevelBeLoaded(destination)) return null;
            var operation = SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
            if (operation != null) source.AcceptStageTransfer(pending.Clone());
            return operation;
        }
        internal static bool Matches(Scene scene, string sceneName)
        {
            return string.Equals(scene.path, sceneName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(scene.name, Path.GetFileNameWithoutExtension(sceneName), StringComparison.OrdinalIgnoreCase);
        }
        internal static SessionState Consume(Scene scene)
        {
            if (pending == null) return null;
            // An unrelated manual load never inherits a pending stage's progress.
            var state = Matches(scene, destination) ? pending : null;
            DiscardPending();
            return state;
        }
    }
}
