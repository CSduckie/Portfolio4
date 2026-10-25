using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.InputSystem;
namespace MirrorOfLife.Editor
{
    // Durable reports also cover domain reloads in MCP-triggered Test Runner jobs.
    [InitializeOnLoad]
    public static class AcceptanceTestRunner
    {
        const string InputScope = "MOL.TestInput.";
        static readonly Recorder recorder = new Recorder();
        static TestRunnerApi api;
        static bool InputRoutingActive { get { return UnityEditor.SessionState.GetBool(InputScope+"Active",false); } }

        static AcceptanceTestRunner()
        {
            TestRunnerApi.RegisterTestCallback(recorder);
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.quitting += RestoreInputRouting;
            // Play Mode reloads static fields. SessionState retains the original values
            // without changing or saving any production InputSettings asset.
            if(InputRoutingActive)
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode) ApplyInputRouting();
                else RestoreInputRouting();
            }
        }
        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if(!InputRoutingActive) return;
            if(state==PlayModeStateChange.EnteredPlayMode) ApplyInputRouting();
            else if(state==PlayModeStateChange.EnteredEditMode) RestoreInputRouting();
        }
        static void BeginInputRouting()
        {
            if(!InputRoutingActive)
            {
                UnityEditor.SessionState.SetInt(InputScope+"Background",(int)InputSystem.settings.backgroundBehavior);
                UnityEditor.SessionState.SetInt(InputScope+"Editor",(int)InputSystem.settings.editorInputBehaviorInPlayMode);
                UnityEditor.SessionState.SetBool(InputScope+"RunInBackground",Application.runInBackground);
                UnityEditor.SessionState.SetBool(InputScope+"Active",true);
            }
            ApplyInputRouting();
        }
        static void ApplyInputRouting()
        {
            // Real queued keyboard/mouse events must reach player updates even when
            // another editor panel or another application has focus during automation.
            Application.runInBackground=true;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }
        static void RestoreInputRouting()
        {
            if(!InputRoutingActive) return;
            InputSystem.settings.backgroundBehavior=(InputSettings.BackgroundBehavior)UnityEditor.SessionState.GetInt(InputScope+"Background",0);
            InputSystem.settings.editorInputBehaviorInPlayMode=(InputSettings.EditorInputBehaviorInPlayMode)UnityEditor.SessionState.GetInt(InputScope+"Editor",0);
            Application.runInBackground=UnityEditor.SessionState.GetBool(InputScope+"RunInBackground",false);
            UnityEditor.SessionState.EraseBool(InputScope+"Active");
            UnityEditor.SessionState.EraseInt(InputScope+"Background");
            UnityEditor.SessionState.EraseInt(InputScope+"Editor");
            UnityEditor.SessionState.EraseBool(InputScope+"RunInBackground");
        }
        public static void RunEditMode()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            UnityEditor.SessionState.SetString("MOL.TestMode","EditMode");
            api=ScriptableObject.CreateInstance<TestRunnerApi>();
            api.Execute(new ExecutionSettings(new Filter { testMode=TestMode.EditMode, assemblyNames=new[]{"MirrorOfLife.EditModeTests"} }) { runSynchronously=true });
        }
        public static void RunPlayMode()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            UnityEditor.SessionState.SetString("MOL.TestMode","PlayMode");
            api=ScriptableObject.CreateInstance<TestRunnerApi>();
            try
            {
                api.Execute(new ExecutionSettings(new Filter { testMode=TestMode.PlayMode, assemblyNames=new[]{"MirrorOfLife.PlayModeTests"} }));
            }
            catch { RestoreInputRouting(); throw; }
        }
        [Serializable] public class Report
        {
            public string mode; public string result; public int passed; public int failed; public int skipped;
            public bool testInputRouting; public string backgroundBehavior; public string editorInputBehavior;
            public bool runInBackground; public List<Entry> tests=new List<Entry>();
        }
        [Serializable] public class Entry { public string name; public string result; public string message; }
        sealed class Recorder : IErrorCallbacks
        {
            public void RunStarted(ITestAdaptor test)
            {
                if(test.TestMode==TestMode.PlayMode) BeginInputRouting();
            }
            public void TestStarted(ITestAdaptor test)
            {
                if(InputRoutingActive) ApplyInputRouting();
            }
            public void TestFinished(ITestResultAdaptor result) {}
            public void OnError(string message) { RestoreInputRouting(); }
            public void RunFinished(ITestResultAdaptor result)
            {
                try
                {
                    var report=new Report
                    {
                        mode=UnityEditor.SessionState.GetString("MOL.TestMode","Unity"), result=result.ResultState,
                        passed=result.PassCount, failed=result.FailCount, skipped=result.SkipCount,
                        testInputRouting=InputRoutingActive,
                        backgroundBehavior=InputSystem.settings.backgroundBehavior.ToString(),
                        editorInputBehavior=InputSystem.settings.editorInputBehaviorInPlayMode.ToString(),
                        runInBackground=Application.runInBackground
                    };
                    Collect(result,report.tests);
                    string dir=Path.GetFullPath("Documentation/Verification"); Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir,report.mode+"_Results.json"),JsonUtility.ToJson(report,true));
                    TestRunnerApi.SaveResultToFile(result,Path.Combine(dir,report.mode+"_Results.xml"));
                    Debug.Log("MOL verification: "+report.mode+" "+report.passed+" passed, "+report.failed+" failed.");
                }
                finally { RestoreInputRouting(); }
            }
            static void Collect(ITestResultAdaptor r,List<Entry> entries)
            {
                if(!r.Test.IsSuite) entries.Add(new Entry { name=r.Test.FullName,result=r.ResultState,message=r.Message });
                if(r.Children!=null) foreach(var child in r.Children) Collect(child,entries);
            }
        }
    }
}
