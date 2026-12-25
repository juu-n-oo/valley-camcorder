using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZULY00.FaceStamps
{
    [DisallowMultipleComponent]
    public sealed class NazinFaceStampController : MonoBehaviour
    {
        [SerializeField] private Renderer faceOverlay;
        [SerializeField, Min(0)] private int materialIndex = 0;
        [SerializeField] private string initialExpression = "neutral";
        private const string Root = "NazinFace/";
        private static readonly int EyesId = Shader.PropertyToID("_EyesTex");
        private static readonly int BrowsId = Shader.PropertyToID("_BrowsTex");
        private static readonly int MouthId = Shader.PropertyToID("_MouthTex");
        private readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        private MaterialPropertyBlock block;
        private Texture2D clear, eyes, brows, mouth;
        private bool initialized;
        public string CurrentExpression { get; private set; }
        public bool IsBlinking { get; private set; }
        private void Awake() { if (faceOverlay) Initialize(); }
        public bool Bind(Renderer renderer)
        {
            if (initialized) return renderer == faceOverlay;
            faceOverlay = renderer;
            Initialize();
            return initialized;
        }
        private void OnEnable() { if (initialized) Apply(); }
        private void Initialize()
        {
            if (initialized) return;
            if (!faceOverlay) { Debug.LogError("Assign the dedicated face overlay renderer.", this); return; }
            var mats = faceOverlay.sharedMaterials;
            if (materialIndex >= mats.Length || !mats[materialIndex] ||
                !mats[materialIndex].HasProperty(EyesId) || !mats[materialIndex].HasProperty(BrowsId) || !mats[materialIndex].HasProperty(MouthId))
            { Debug.LogError("Face overlay material/slot does not support all three face stamp properties.", this); return; }
            clear = Load("clear");
            if (!clear) return;
            block = new MaterialPropertyBlock();
            eyes = brows = mouth = clear;
            initialized = true;
            if (!SetExpression(initialExpression)) Apply();
        }
        private Texture2D Load(string name)
        {
            if (cache.TryGetValue(name, out var t)) return t;
            t = Resources.Load<Texture2D>(Root + name);
            if (!t) { Debug.LogError("Missing face stamp: " + name, this); return null; }
            cache.Add(name, t);
            return t;
        }
        // All layers are resolved first; no partial updates and no texture painting.
        public bool SetExpression(string id)
        {
            if (!initialized || string.IsNullOrEmpty(id)) return false;
            var e = Load(id + "__eyes"); var b = Load(id + "__brows"); var m = Load(id + "__mouth");
            if (!e || !b || !m) return false;
            eyes = e; brows = b; mouth = m; CurrentExpression = id; IsBlinking = false;
            Apply(); return true;
        }
        // Change all or individual layers using existing IDs; null preserves the current slot.
        // The eye pair includes its own validated pupils. Never mix loose pupil masks at runtime.
        public bool SetParts(string eyeExpression, string browExpression, string mouthExpression)
        {
            if (!initialized) return false;
            var e = eyeExpression == null ? eyes : Load(eyeExpression + "__eyes");
            var b = browExpression == null ? brows : Load(browExpression + "__brows");
            var m = mouthExpression == null ? mouth : Load(mouthExpression + "__mouth");
            if (!e || !b || !m) return false;
            eyes = e; brows = b; mouth = m; IsBlinking = false; CurrentExpression = "custom";
            Apply(); return true;
        }
        public bool SetSpeechMouth(string shape)
        {
            if (!initialized || string.IsNullOrEmpty(shape)) return false;
            var t = Load("mouthlib__" + shape); if (!t) return false;
            mouth = t; Apply(); return true;
        }
        // Call after speaking to restore the emotional mouth, without changing eyes/brows.
        public bool RestoreExpressionMouth(string expressionId)
        {
            if (!initialized) return false;
            var t = Load(expressionId + "__mouth"); if (!t) return false;
            mouth = t; Apply(); return true;
        }
        public bool SetBlink(bool value)
        {
            if (!initialized) return false;
            if (value == IsBlinking) return true;
            if (value && !Load("blink__eyes")) return false;
            IsBlinking = value; Apply(); return true;
        }
        public void ClearFace()
        {
            if (!initialized) return;
            eyes = brows = mouth = clear; IsBlinking = false; CurrentExpression = "clear"; Apply();
        }
        static readonly int GazeId=Shader.PropertyToID("_Gaze");
        Vector2 gaze;
        public void SetGaze(Vector2 value){
            if(!initialized||!faceOverlay)return;
            gaze=value;
            faceOverlay.GetPropertyBlock(block,materialIndex);
            WriteGaze();
            faceOverlay.SetPropertyBlock(block,materialIndex);
        }
        void WriteGaze(){
            int pose=IsBlinking?0:CurrentExpression switch{
                "neutral"=>1,"determined"=>2,"surprised"=>3,"tired"=>4,_=>0};
            block.SetVector(GazeId,new Vector4(gaze.x,gaze.y,pose,0));
        }
        private void Apply()
        {
            if (!initialized || !faceOverlay) return;
            // Preserve unrelated per-renderer properties; overwrite every expression slot atomically.
            faceOverlay.GetPropertyBlock(block, materialIndex);
            WriteGaze();
            block.SetTexture(EyesId, IsBlinking ? Load("blink__eyes") : eyes);
            block.SetTexture(BrowsId, brows);
            block.SetTexture(MouthId, mouth);
            faceOverlay.SetPropertyBlock(block, materialIndex);
        }
        public void Preload(string[] expressionIds)
        {
            if (!initialized || expressionIds == null) return;
            foreach (var id in expressionIds) { Load(id + "__eyes"); Load(id + "__brows"); Load(id + "__mouth"); }
        }
    }
}
