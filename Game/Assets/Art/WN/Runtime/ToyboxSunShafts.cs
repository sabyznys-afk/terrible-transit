using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace TerribleTransit.WN
{
    /// <summary>
    /// Screen-space sun shafts for URP's render graph: a quarter-resolution mask of the sky around the sun (cut by
    /// depth and by the sky's clouds), two radial blurs toward the sun and one additive composite. It needs no renderer
    /// feature: <see cref="ToyboxWeather"/> enqueues it per camera, and only when <see cref="Prepare"/> says there is
    /// something to see, so it costs nothing at night, with the sun behind the viewer or with strength zero.
    /// </summary>
    public sealed class ToyboxSunShafts : ScriptableRenderPass, System.IDisposable
    {
        const string ShaderResource = "ToyboxSunShafts";
        const int Downsample = 4, MaskPass = 0, BlurPass = 1, CompositePass = 2;

        static readonly int DepthId = Shader.PropertyToID("_TT_ShaftDepth"), SourceId = Shader.PropertyToID("_TT_ShaftSource"),
            FlipId = Shader.PropertyToID("_TT_ShaftFlip"), DepthFlipId = Shader.PropertyToID("_TT_ShaftDepthFlip"),
            SunId = Shader.PropertyToID("_TT_ShaftSun"), RightId = Shader.PropertyToID("_TT_ShaftRight"),
            UpId = Shader.PropertyToID("_TT_ShaftUp"), ForwardId = Shader.PropertyToID("_TT_ShaftForward"),
            ProjectionId = Shader.PropertyToID("_TT_ShaftProjection"), ParamsId = Shader.PropertyToID("_TT_ShaftParams"),
            TexelId = Shader.PropertyToID("_TT_ShaftTexel"), BlurId = Shader.PropertyToID("_TT_ShaftBlur"),
            ColourId = Shader.PropertyToID("_TT_ShaftColour");

        class PassData
        {
            public Material Material;
            public MaterialPropertyBlock Block;
            public int Pass;
            public TextureHandle Depth, Source, Target;
            public Vector4 Sun, Right, Up, Forward, Projection, Params, Texel, Blur, Colour;
        }

        Material _material;
        Vector3 _toSun;
        Vector2 _sunScreen;
        Color _colour;
        float _clouds, _cloudBlock, _hazeLeak;

        public ToyboxSunShafts()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            profilingSampler = new ProfilingSampler("ToyboxSunShafts");
            var shader = Resources.Load<Shader>(ShaderResource);
            if (shader != null && shader.isSupported) _material = CoreUtils.CreateEngineMaterial(shader);
            else Debug.LogWarning("sun shafts: shader " + ShaderResource + " is missing or unsupported");
        }

        public void Dispose()
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }

        /// <summary>
        /// How much of the effect this view gets, 0..1: none with the sun behind the camera or far outside the picture.
        /// </summary>
        /// <param name="facing">Cosine of the angle between the view direction and the sun.</param>
        /// <param name="sunViewport">The sun in viewport coordinates.</param>
        public static float Visibility(float facing, Vector2 sunViewport)
        {
            var front = Mathf.InverseLerp(0.12f, 0.55f, facing);
            var outside = Mathf.Max(0f, Mathf.Max(Mathf.Max(-sunViewport.x, sunViewport.x - 1f), Mathf.Max(-sunViewport.y, sunViewport.y - 1f)));
            var near = 1f - Mathf.Clamp01(outside / 0.8f);
            return front * front * (3f - 2f * front) * (near * near * (3f - 2f * near));
        }

        /// <summary>Sets the pass up for one camera; false when there is nothing to draw and it must not be enqueued.</summary>
        /// <param name="toSun">Unit direction to the sun.</param>
        /// <param name="colour">Sun colour as the preset has it (sRGB).</param>
        /// <param name="strength">The preset's shaft strength; 0 switches the effect off.</param>
        public bool Prepare(Camera camera, Vector3 toSun, Color colour, float strength, float clouds, float cloudBlock, float hazeLeak)
        {
            if (_material == null || strength <= 0f || camera.orthographic || toSun.y <= 0f) return false;
            var facing = Vector3.Dot(camera.transform.forward, toSun);
            if (facing <= 0.12f) return false;
            var at = camera.WorldToViewportPoint(camera.transform.position + toSun * 1000f);
            var amount = Visibility(facing, at) * strength;
            if (amount < 0.005f) return false;
            _toSun = toSun;
            _sunScreen = at;
            _colour = (QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour) * amount;
            _clouds = clouds; _cloudBlock = cloudBlock; _hazeLeak = hazeLeak;
            return true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var cameraData = frameData.Get<UniversalCameraData>();
            var depth = resources.cameraDepthTexture;
            var target = resources.activeColorTexture;
            if (_material == null || !depth.IsValid() || !target.IsValid()) return;

            var full = cameraData.cameraTargetDescriptor;
            var desc = new TextureDesc(Mathf.Max(1, full.width / Downsample), Mathf.Max(1, full.height / Downsample))
            {
                colorFormat = GraphicsFormat.R16_SFloat, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                name = "_TT_ShaftMask"
            };
            var mask = renderGraph.CreateTexture(desc);
            desc.name = "_TT_ShaftBlurLong";
            var longBlur = renderGraph.CreateTexture(desc);
            desc.name = "_TT_ShaftBlur";
            var blurred = renderGraph.CreateTexture(desc);

            var camera = cameraData.camera;
            var projection = camera.projectionMatrix;
            var view = camera.transform;
            var aspect = full.width / (float)Mathf.Max(1, full.height);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Sun shafts mask", out var data, profilingSampler))
            {
                Fill(data, MaskPass, depth, default, mask);
                data.Sun = _toSun;
                data.Right = view.right; data.Up = view.up; data.Forward = view.forward;
                data.Projection = new Vector4(1f / projection.m00, 1f / projection.m11, projection.m02 / projection.m00, projection.m12 / projection.m11);
                data.Params = new Vector4(_clouds, _cloudBlock, _hazeLeak, 0f);
                data.Texel = new Vector4(1f / Mathf.Max(1, full.width), 1f / Mathf.Max(1, full.height), 0f, 0f);
                builder.UseTexture(depth);
                builder.SetRenderAttachment(mask, 0, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                {
                    d.Block.Clear();
                    d.Block.SetTexture(DepthId, d.Depth);
                    d.Block.SetFloat(FlipId, Flip(context, d.Depth));
                    d.Block.SetVector(SunId, d.Sun);
                    d.Block.SetVector(RightId, d.Right);
                    d.Block.SetVector(UpId, d.Up);
                    d.Block.SetVector(ForwardId, d.Forward);
                    d.Block.SetVector(ProjectionId, d.Projection);
                    d.Block.SetVector(ParamsId, d.Params);
                    d.Block.SetVector(TexelId, d.Texel);
                    CoreUtils.DrawFullScreen(context.cmd, d.Material, d.Block, d.Pass);
                });
            }

            Blur(renderGraph, "Sun shafts long blur", depth, mask, longBlur, 1f, aspect);
            Blur(renderGraph, "Sun shafts short blur", depth, longBlur, blurred, 1f / 12f, aspect);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Sun shafts composite", out var data, profilingSampler))
            {
                Fill(data, CompositePass, depth, blurred, target);
                data.Colour = _colour;
                builder.UseTexture(depth);
                builder.UseTexture(blurred);
                builder.SetRenderAttachment(target, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                {
                    d.Block.Clear();
                    d.Block.SetTexture(DepthId, d.Depth);
                    d.Block.SetTexture(SourceId, d.Source);
                    d.Block.SetFloat(DepthFlipId, Mathf.Abs(Flip(context, d.Depth) - Flip(context, d.Target)));
                    d.Block.SetVector(ColourId, d.Colour);
                    CoreUtils.DrawFullScreen(context.cmd, d.Material, d.Block, d.Pass);
                });
            }
        }

        void Blur(RenderGraph renderGraph, string name, TextureHandle depth, TextureHandle from, TextureHandle to, float reach, float aspect)
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>(name, out var data, profilingSampler))
            {
                Fill(data, BlurPass, depth, from, to);
                data.Blur = new Vector4(_sunScreen.x, _sunScreen.y, reach, aspect);
                builder.UseTexture(from);
                builder.SetRenderAttachment(to, 0, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                {
                    d.Block.Clear();
                    d.Block.SetTexture(SourceId, d.Source);
                    d.Block.SetFloat(FlipId, Flip(context, d.Depth));   // the masks keep the depth texture's layout
                    d.Block.SetVector(BlurId, d.Blur);
                    CoreUtils.DrawFullScreen(context.cmd, d.Material, d.Block, d.Pass);
                });
            }
        }

        void Fill(PassData data, int pass, TextureHandle depth, TextureHandle source, TextureHandle target)
        {
            data.Material = _material;
            if (data.Block == null) data.Block = new MaterialPropertyBlock();   // pass data is pooled, so this is made once
            data.Pass = pass;
            data.Depth = depth; data.Source = source; data.Target = target;
        }

        /// <summary>1 when v = 0 of the texture is the top of the picture.</summary>
        static float Flip(RasterGraphContext context, in TextureHandle texture) =>
            context.GetTextureUVOrigin(in texture) == TextureUVOrigin.TopLeft ? 1f : 0f;
    }
}
