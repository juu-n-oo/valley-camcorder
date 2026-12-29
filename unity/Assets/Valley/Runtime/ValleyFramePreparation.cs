#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Capture the exact render states created by the Windows player. Generic
    // keyword lists miss the vertex streams and pass attachments on DX12.
    internal static class ValleyFramePreparation
    {
        static GraphicsStateCollection states;
        static JobHandle warm;
        static string capture;
        static double start;
        static int previous;
        static bool pending,full;
        const string StateFile="FieldDX12.graphicsstate";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D12)return;
            var flags=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(flags,"--index-review");
            bool record=Array.IndexOf(flags,"--record-field")>=0&&i>=0&&i+1<flags.Length;
            if(record&&!Debug.isDebugBuild){
                Debug.LogWarning("FIELD PSO capture requires a development build.");
                return;
            }
            if(!record&&Array.IndexOf(flags,"--field-cache")<0)return;
            try{
                states=new GraphicsStateCollection();
                if(record){
                    capture=Path.Combine(flags[i+1],StateFile);
                    if(!states.BeginTrace()){Debug.LogWarning("FIELD PSO unavailable");Release();return;}
                    Application.quitting+=Save;
                    Debug.Log($"FIELD PSO tracing {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
                    return;
                }
                string path=Path.Combine(Application.streamingAssetsPath,StateFile);
                if(!File.Exists(path)||!states.LoadFromFile(path)||states.variantCount==0||
                   states.runtimePlatform!=Application.platform||states.graphicsDeviceType!=SystemInfo.graphicsDeviceType){
                    Debug.LogWarning("FIELD PSO skipped, no matching state file");
                    Release();return;
                }
                start=Time.realtimeSinceStartupAsDouble;
                full=Array.IndexOf(flags,"--warm-entire-field")>=0;
                Debug.Log($"FIELD PSO priming variants={states.variantCount} states={states.totalGraphicsStateCount} quality={states.qualityLevelName} all={full}");
                Queue();
                Application.quitting+=Finish;
            }catch(Exception error){
                Debug.LogWarning("FIELD PSO setup: "+error.Message);
                Release();
            }
        }

        static void Save(){
            try{
                if(states.isTracing)states.EndTrace();
                bool written=states.variantCount>0&&states.SaveToFile(capture);
                Debug.Log($"FIELD PSO capture variants={states.variantCount} states={states.totalGraphicsStateCount} api={states.graphicsDeviceType} platform={states.runtimePlatform} quality={states.qualityLevelName} saved={written}");
            }finally{Release();}
        }

        static void Release(){
            pending=false;
            if(states)UnityEngine.Object.Destroy(states);
            states=null;
        }

        static void Finish(){
            if(pending)warm.Complete();
            Release();
        }

        static void Queue(){
            previous=states.completedWarmupCount;
            warm=full?states.WarmUp(default):states.WarmUpProgressively(24,default);
            JobHandle.ScheduleBatchedJobs();
            pending=true;
        }

        internal static void Tick(){
            if(capture!=null&&states&&states.isTracing&&FieldTrace.Timing){
                int count=states.totalGraphicsStateCount;
                if(count!=previous){
                    FieldTrace.Record($"PIPESET frame={Time.frameCount} total={count} delta={count-previous} variants={states.variantCount}");
                    previous=count;
                }
                return;
            }
            if(!pending||!warm.IsCompleted)return;
            warm.Complete();
            if(!full&&!states.isWarmedUp&&states.completedWarmupCount>previous){Queue();return;}
            Debug.Log($"FIELD PSO done={states.isWarmedUp} compiled={states.completedWarmupCount}/{states.totalGraphicsStateCount} frame={Time.frameCount} elapsedMs={(Time.realtimeSinceStartupAsDouble-start)*1000:F1}");
            Application.quitting-=Finish;
            Release();
        }
    }
}
#endif
