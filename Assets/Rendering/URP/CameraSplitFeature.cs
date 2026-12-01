using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// The camera split and the full-screen effects on the Universal pipeline. Four passes:
/// on the far camera, its depth written as eye depth into _FarEyeDepth;
/// on the near camera, the far camera's picture drawn in first, so the near one draws over it;
/// after the near camera's opaques, PlanetEffects' full-screen chain (ImageEffectOpaque's place in the frame);
/// and after its transparents, the effects that stand for being inside something (CabinFlood, SunInterior).
/// Bloom and FXAA are the pipeline's own (UrpLook, CameraSplit).
public class CameraSplitFeature : ScriptableRendererFeature
{
	private FarDepthPass _farDepth;
	private FarColourPass _farColour;
	private PlanetEffectsPass _planets;
	private InsidePass _inside;

	public override void Create()
	{
		_farDepth = new FarDepthPass { renderPassEvent = RenderPassEvent.AfterRenderingSkybox + 1 };
		_farColour = new FarColourPass { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques - 1 };
		_planets = new PlanetEffectsPass { renderPassEvent = RenderPassEvent.AfterRenderingSkybox + 1 };
		_inside = new InsidePass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
	}

	public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
	{
		Camera camera = renderingData.cameraData.camera;
		CameraSplit split = camera.GetComponentInParent<CameraSplit>();
		if (!split)
		{
			return;
		}
		if (split.IsFar(camera))
		{
			_farDepth.Split = split;
			renderer.EnqueuePass(_farDepth);
		}
		else
		{
			_farColour.Split = split;
			if (split.FarColour)
			{
				renderer.EnqueuePass(_farColour);
			}
			_planets.Post = camera.GetComponent<CustomPostProcessing>();
			if (_planets.Post)
			{
				renderer.EnqueuePass(_planets);
			}
			_inside.Flood = camera.GetComponent<CabinFlood>();
			_inside.Star = camera.GetComponent<SunInterior>();
			if (_inside.Flood || _inside.Star)
			{
				renderer.EnqueuePass(_inside);
			}
		}
	}

	private class FarDepthPass : ScriptableRenderPass
	{
		public CameraSplit Split;

		private class Data
		{
			public RenderTexture Target;
			public Material Material;
			public TextureHandle Depth;
		}

		public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
		{
			UniversalResourceData resources = frameData.Get<UniversalResourceData>();
			RenderTexture target = Split.FarEyeDepthTarget();
			if (!target || !resources.cameraDepthTexture.IsValid())
			{
				return;
			}
			using (IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass<Data>("Far Eye Depth", out Data data))
			{
				data.Target = target;
				data.Material = Split.DepthMaterial;
				data.Depth = resources.cameraDepthTexture;
				builder.UseTexture(data.Depth);
				builder.AllowPassCulling(false);
				builder.AllowGlobalStateModification(true);
				builder.SetRenderFunc((Data d, UnsafeGraphContext context) =>
				{
					CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
					cmd.SetGlobalTexture("_FarRawDepth", d.Depth);
					cmd.Blit(null, d.Target, d.Material);
					cmd.SetGlobalTexture("_FarEyeDepth", d.Target);
				});
			}
		}
	}

	private class FarColourPass : ScriptableRenderPass
	{
		public CameraSplit Split;

		private class Data
		{
			public RenderTexture Far;
			public TextureHandle Colour;
		}

		public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
		{
			UniversalResourceData resources = frameData.Get<UniversalResourceData>();
			// Its picture has a depth buffer too, so the render graph can't import it as a colour texture: a plain blit
			using (IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass<Data>("Far Camera's Picture", out Data data))
			{
				data.Far = Split.FarColour;
				data.Colour = resources.activeColorTexture;
				builder.UseTexture(data.Colour, AccessFlags.ReadWrite);
				builder.AllowPassCulling(false);
				builder.SetRenderFunc((Data d, UnsafeGraphContext context) =>
				{
					CommandBufferHelpers.GetNativeCommandBuffer(context.cmd).Blit(d.Far, d.Colour);
				});
			}
		}
	}

	private class InsidePass : ScriptableRenderPass
	{
		public CabinFlood Flood;
		public SunInterior Star;

		private class Data
		{
			public TextureHandle Colour, Temporary;
			public Material Flood, Star;
		}

		public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
		{
			Material flood = Flood ? Flood.Effect() : null;
			Material star = Star ? Star.Effect() : null;
			if (!flood && !star)
			{
				return;
			}
			UniversalResourceData resources = frameData.Get<UniversalResourceData>();
			TextureDesc desc = resources.activeColorTexture.GetDescriptor(renderGraph);
			desc.name = "Inside Effects";
			desc.msaaSamples = MSAASamples.None;
			desc.depthBufferBits = DepthBits.None;
			desc.clearBuffer = false;
			TextureHandle temporary = renderGraph.CreateTexture(desc);

			using (IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass<Data>("Inside Effects", out Data data))
			{
				data.Colour = resources.activeColorTexture;
				data.Temporary = temporary;
				data.Flood = flood;
				data.Star = star;
				builder.UseTexture(data.Colour, AccessFlags.ReadWrite);
				builder.UseTexture(temporary, AccessFlags.ReadWrite);
				builder.UseAllGlobalTextures(true);
				builder.AllowPassCulling(false);
				builder.SetRenderFunc((Data d, UnsafeGraphContext context) =>
				{
					CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
					foreach (Material material in new[] { d.Flood, d.Star })
					{
						if (material)
						{
							cmd.Blit(d.Colour, d.Temporary);
							cmd.Blit(d.Temporary, d.Colour, material);
						}
					}
				});
			}
		}
	}

	private class PlanetEffectsPass : ScriptableRenderPass
	{
		public CustomPostProcessing Post;
		private RenderTexture _screenCopy;
		private Material _skyCopy;
		private static readonly int SkyBeyondId = Shader.PropertyToID("_SkyBeyond");

		private class Data
		{
			public TextureHandle Colour, Temporary;
			public List<Material> Materials;
			public List<CloudEffect> Clouds;
			public Camera Camera;
			public RenderTexture ScreenCopy;
			public Material SkyCopy;
			public CustomPostProcessing Post;
		}

		public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
		{
			UniversalCameraData camera = frameData.Get<UniversalCameraData>();
			UniversalResourceData resources = frameData.Get<UniversalResourceData>();
			PlanetEffects planets = null;
			foreach (PostProcessingEffect effect in Post.effects)
			{
				if (effect is PlanetEffects p)
				{
					planets = p;
				}
			}
			if (!planets)
			{
				return;
			}
			PlanetEffects.CameraOverride = camera.camera;
			List<Material> materials = planets.GetMaterials();
			PlanetEffects.CameraOverride = null;
			if (materials == null || materials.Count == 0)
			{
				return;
			}

			// What the built-in's OnRenderImage raised: the finished picture for the stars to fade behind bright things. A
			// small copy will do: they only need the picture's brightness
			if (!_screenCopy)
			{
				_screenCopy = new RenderTexture(960, 540, 0, RenderTextureFormat.ARGB32) { name = "Screen Copy", hideFlags = HideFlags.DontSave };
			}

			if (!_skyCopy)
			{
				Shader skyCopy = Shader.Find("Hidden/SkyCopy");
				_skyCopy = skyCopy ? new Material(skyCopy) { hideFlags = HideFlags.DontSave } : null;
			}

			TextureDesc desc = resources.activeColorTexture.GetDescriptor(renderGraph);
			desc.name = "Planet Effects";
			desc.msaaSamples = MSAASamples.None;
			desc.depthBufferBits = DepthBits.None;
			desc.clearBuffer = false;
			TextureHandle a = renderGraph.CreateTexture(desc);
			desc.name = "Planet Effects 2";
			TextureHandle b = renderGraph.CreateTexture(desc);

			using (IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass<Data>("Planet Effects", out Data data))
			{
				data.Colour = resources.activeColorTexture;
				data.Temporary = a;
				data.Materials = materials;
				data.Clouds = planets.PendingClouds;
				data.Camera = camera.camera;
				data.ScreenCopy = _screenCopy;
				data.SkyCopy = _skyCopy;
				data.Post = Post;
				TextureHandle other = b;
				builder.UseTexture(data.Colour, AccessFlags.ReadWrite);
				builder.UseTexture(a, AccessFlags.ReadWrite);
				builder.UseTexture(b, AccessFlags.ReadWrite);
				builder.UseAllGlobalTextures(true);
				builder.AllowPassCulling(false);
				builder.AllowGlobalStateModification(true);
				builder.SetRenderFunc((Data d, UnsafeGraphContext context) =>
				{
					CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
					foreach (CloudEffect clouds in d.Clouds)
					{
						clouds.Draw(cmd);
					}
					cmd.Blit(d.Colour, d.Temporary);
					TextureHandle source = d.Temporary, target = other;
					foreach (Material material in d.Materials)
					{
						cmd.Blit(source, target, material);
						(source, target) = (target, source);
					}
					cmd.Blit(source, d.Colour);
					// (with which pixels are sky in its alpha, so nothing solid in it dims the stars a frame later)
					if (d.SkyCopy)
					{
						d.SkyCopy.SetFloat(SkyBeyondId, 0.9f * (CameraSplit.Active ? CameraSplit.FarDistance : d.Camera.farClipPlane));
						cmd.Blit(d.Colour, d.ScreenCopy, d.SkyCopy);
					}
					else
					{
						cmd.Blit(d.Colour, d.ScreenCopy);
					}
					d.Post.RaiseComplete(d.ScreenCopy);
				});
			}
		}
	}
}
