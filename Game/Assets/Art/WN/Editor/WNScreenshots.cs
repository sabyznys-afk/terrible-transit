using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>Renders the proof scenes with URP into PNG files. Needs a graphics device (no -nographics).</summary>
    public static class WNScreenshots
    {
        public static void CaptureAll()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.LogError("WN screenshots need a graphics device; run without -nographics.");
                return;
            }
            var async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                Bus();
                Passenger();
                Street();
                WNOptional.Screenshots();
            }
            finally { ShaderUtil.allowAsyncCompilation = async; }
            // Leave an empty scene so sampled poses are never saved.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static void Bus()
        {
            EditorSceneManager.OpenScene(WNProofBuilder.BusScene);
            Shot("bus_exterior", new Vector3(11f, 3.4f, 12.5f), new Vector3(0f, 1.4f, 0f), 40f);
            Shot("bus_exterior_driver_side", new Vector3(-11f, 3.4f, -11f), new Vector3(0f, 1.4f, 0f), 40f);
            Shot("bus_interior", new Vector3(0.1f, 1.82f, 3.3f), new Vector3(-0.1f, 1.25f, -3f), 70f);
            Shot("bus_interior_front", new Vector3(0.2f, 1.82f, 1.6f), new Vector3(-0.15f, 1.3f, 5.5f), 70f);
        }

        static void Passenger()
        {
            EditorSceneManager.OpenScene(WNProofBuilder.PassengerScene);
            var walker = GameObject.Find("PassengerWalk");
            var idle = GameObject.Find("PassengerIdle");
            var walk = WNProofBuilder.Clip(WNProofBuilder.PassengerFbx, "walk");
            Prepare(idle, WNProofBuilder.Clip(WNProofBuilder.PassengerFbx, "idle"), 1f);
            Prepare(walker, walk, 0f);
            Shot("passenger_scene", new Vector3(1.2f, 1.5f, 3.6f), new Vector3(0f, 0.9f, 0f), 35f);

            idle.SetActive(false);
            var x = walker.transform.position.x;
            var phases = new[] { ("a", 0f), ("b", 0.25f) };
            foreach (var (suffix, phase) in phases)
            {
                Prepare(walker, walk, walk.length * phase);
                Shot("passenger_walk_phase_" + suffix, new Vector3(x + 3.4f, 1.1f, 1.2f), new Vector3(x, 0.9f, 0f), 35f, 900, 900);
            }
        }

        static void Street()
        {
            EditorSceneManager.OpenScene(WNProofBuilder.StreetScene);
            Prepare(GameObject.Find("PassengerWaiting"), WNProofBuilder.Clip(WNProofBuilder.PassengerFbx, "idle"), 1f);
            Prepare(GameObject.Find("PassengerWalking"), WNProofBuilder.Clip(WNProofBuilder.PassengerFbx, "walk"), 0f);
            Shot("street_overview", new Vector3(-3f, 7.5f, 1f), new Vector3(2f, 1f, 30f), 55f);
            Shot("street_bus_stop", new Vector3(1.6f, 2.6f, 39.5f), new Vector3(4.4f, 1.2f, 28.5f), 50f);
            Shot("street_from_road", new Vector3(-3.0f, 1.7f, 40f), new Vector3(3.5f, 1.4f, 28f), 60f);
        }

        static void Prepare(GameObject character, AnimationClip clip, float time)
        {
            clip.SampleAnimation(character, time);
            foreach (var smr in character.GetComponentsInChildren<SkinnedMeshRenderer>())
                smr.forceMatrixRecalculationPerRender = true;
        }

        public static void Shot(string name, Vector3 from, Vector3 to, float fov, int width = 1600, int height = 900)
        {
            var camera = Camera.main;
            camera.transform.position = from;
            camera.transform.LookAt(to);
            camera.fieldOfView = fov;

            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            // The first request warms up shaders and environment lighting.
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderPipeline.SubmitRenderRequest(camera, request);

            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;

            Directory.CreateDirectory(WNValidation.ReportDir);
            File.WriteAllBytes(Path.Combine(WNValidation.ReportDir, name + ".png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
