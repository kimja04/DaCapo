using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// Dacapo > UI > Setup Title Scene : 3D 인트로·타이틀 씬(Scenes/Title.unity)을 새로 조립하고 빌드 씬 목록 맨 앞에 넣습니다.
    /// 빽빽한 5층 건물이 늘어선 밤 시내(케니 CC0 Modular Buildings · City Kit Roads · Retro Urban),
    /// 그중 한 건물(아지트 건물)의 5층은 복도와 방을 실제로 지어 창문 너머로 드나들 수 있게 했습니다.
    ///  - 5층 방: 악기와 책상, 낡은 책 (별똥별이 이 방 창으로 떨어진다)
    ///  - 5층 복도: 거리 쪽 창 (엘마가 밖을 보는 자리), 방 문(DaCapo 명패)이 바로 옆
    /// 연출은 IntroDirector가 맡습니다. 다시 실행하면 씬을 처음부터 다시 만듭니다.
    /// 3D는 프로젝트 기본 2D 렌더러로 그릴 수 없어서, URP 에셋의 3D 렌더러(Renderer3D)를 이 씬 카메라만 씁니다.
    /// </summary>
    public static class TitleSceneSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/Title.unity";
        const string GameScene = "Assets/_Project/Scenes/ItemShowcase.unity";
        const string Art = "Assets/_Project/Art/Intro3D";
        const string Kenney = Art + "/Kenney";

        const float BW = 5.6f;      // 모듈 건물 한 칸 너비 (m)
        const float FH = 3.2f;      // 한 층 높이 (m)
        const float MSX = BW, MSY = FH / 0.63f;   // 모듈(1 x 0.63 x 1) → 칸 크기
        const float F = 0.28f;      // 가구 키트 → 미터 (가로)
        const float FY = FH / 12.9f;  // 가구 키트 벽 높이 → 한 층 높이
        const float StreetZ = 12f;  // 길 건너편 건물 앞면 위치
        static float TopFloor = 9f;  // 아지트 층(꼭대기 4층) 바닥 높이 (겉껍데기 건물의 꼭대기 창 높이에 맞춰 다시 정한다)

        static readonly Color Warm = new Color(1f, 0.72f, 0.42f);
        static readonly Color Sky = new Color(0.02f, 0.025f, 0.06f);
        public static readonly Color FogNight = new Color(0.09f, 0.065f, 0.15f);
        static Transform root;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static System.Random rnd;

        [MenuItem("Dacapo/UI/Legacy/Setup Old Title Scene")]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            System.IO.Directory.CreateDirectory(Art + "/Materials");
            mats.Clear();
            rnd = new System.Random(7);
            int rendererIndex = EnsureRenderer3D();
            var profile = EnsureVolumeProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            root = new GameObject("Intro3D").transform;

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 58f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 900f;
            cam.allowHDR = true;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.SetRenderer(rendererIndex);
            camData.renderPostProcessing = true;

            var vol = new GameObject("PostProcess", typeof(Volume)).GetComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile; vol.transform.SetParent(root);

            var moon = new GameObject("Moonlight", typeof(Light)).GetComponent<Light>();
            moon.type = LightType.Directional; moon.color = new Color(0.55f, 0.62f, 1f); moon.intensity = 0.3f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(42f, 200f, 0f);
            moon.transform.SetParent(root);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.06f, 0.065f, 0.11f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.007f; RenderSettings.fogColor = FogNight;

            var skyMat = BuildNightSky(cam);
            var skyStarMat = BuildSkyStars();
            var clouds = BuildClouds();
            Prim(PrimitiveType.Sphere, "Moon", root, new Vector3(-160f, 150f, 260f), Vector3.one * 18f, Unlit("Moon", new Color(1f, 0.96f, 0.86f) * 1.6f));
            BuildStreet();
            BuildRows();
            var parts = BuildHideoutBuilding();

            var star = BuildShootingStar(out var starLight, out var trail, out var coreTrail, out var dust, out var glow, out var sparkle);
            var dir = new GameObject("IntroDirector").AddComponent<LegacyIntroDirector>();
            dir.cam = cam;
            dir.star = star; dir.starLight = starLight; dir.starTrail = trail;
            dir.starCoreTrail = coreTrail; dir.starDust = dust; dir.starGlow = glow; dir.starSparkle = sparkle;
            dir.skyMaterial = skyMat; dir.clouds = clouds.ToArray();
            dir.corridorGlowMaterial = mats.ContainsKey("CorridorWindowGlow") ? mats["CorridorWindowGlow"] : null;
            dir.skyStarMaterial = skyStarMat; dir.skyColor = Sky;
            dir.windowGlowMaterial = mats["RoomWindowGlow"];
            dir.interiorLights = parts.lights.ToArray();
            dir.interiorIntensity = parts.intensities.ToArray();
            dir.doorLamp = parts.doorLamp;
            dir.door = parts.door; dir.knob = parts.knob; dir.knobRenderer = parts.knob.GetComponent<Renderer>();
            dir.sign = parts.sign;
            dir.bookCover = parts.bookCover; dir.bookPages = parts.bookPages.ToArray(); dir.bookLight = parts.bookLight;
            dir.curtains = parts.curtains.ToArray(); dir.papers = parts.papers.ToArray();
            dir.sparkMaterial = Unlit("Spark", new Color(1f, 0.9f, 0.65f) * 5f);

            // 카메라 자리
            dir.streetView = Marker("CamStreet", new Vector3(-9f, 4.6f, 9.5f));
            dir.skyLook = Marker("CamSkyLook", new Vector3(2f, 38f, -20f));
            dir.roofHit = Marker("StarHit", parts.roomWindow + new Vector3(0f, 0f, 0.35f));
            // 별이 지나가는 길: 하늘 높은 곳 → 카메라 머리 위를 가로질러 (거리를 훑고) → 방 창으로 미끄러져 들어간다
            dir.starBend = Marker("StarBend", new Vector3(-16f, 26f, 4f));
            dir.corridorOutside = Marker("CamCorridorOutside", parts.corridorShellWindow + new Vector3(0.6f, 0.2f, 6.5f));
            dir.corridorInside = Marker("CamCorridorInside", parts.corridorWindow + new Vector3(0f, -0.15f, -0.3f));
            dir.doorStand = Marker("CamDoorStand", new Vector3(InnerX0 + 0.4f, parts.corridorWindow.y - 0.15f, parts.doorCenter.z - 0.15f));
            dir.outsideLook = Marker("CamOutsideLook", parts.corridorWindow + new Vector3(0f, -1.2f, 22f));
            dir.corridorShellWindow = Marker("CorridorShellWindow", parts.corridorShellWindow);
            dir.doorLook = Marker("CamDoorLook", parts.doorCenter + new Vector3(0f, 0.42f, 0f));
            dir.doorway = Marker("CamDoorway", parts.doorCenter + new Vector3(0.2f, 0.45f, 0f));
            dir.insideA = Marker("CamRoomA", parts.doorCenter + new Vector3(1.5f, 0.45f, -0.4f));
            dir.insideLook = Marker("CamRoomLook", parts.roomCenter + new Vector3(0f, -0.3f, -1.6f));
            dir.insideB = Marker("CamRoomB", parts.bookCenter + new Vector3(-0.9f, 0.4f, -1.6f));
            dir.bookLook = Marker("CamBookLook", parts.bookCenter);
            dir.leanView = Marker("CamLean", parts.bookCenter + new Vector3(0f, 0.78f, -0.78f));

            Toonify(root);
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(GameScene, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath && s.path != GameScene) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[UI] 3D 타이틀 씬 준비 완료: " + ScenePath);
        }

        // ------------------------------------------------------------------ 렌더러 · 후처리

        static int EnsureRenderer3D()
        {
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            const string path = "Assets/Settings/Renderer3D.asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null) { data = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(data, path); AssetDatabase.SaveAssets(); }
            var so = new SerializedObject(urp);
            var list = so.FindProperty("m_RendererDataList");
            var addShadow = so.FindProperty("m_AdditionalLightShadowsSupported");
            if (addShadow != null && !addShadow.boolValue) { addShadow.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(urp); }
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == data) return i;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = data;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            AssetDatabase.SaveAssets();
            return list.arraySize - 1;
        }

        static VolumeProfile EnsureVolumeProfile()
        {
            string path = Art + "/IntroVolume.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(0.9f); bloom.intensity.Override(1.4f); bloom.scatter.Override(0.7f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.78f));
            var vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.34f); vig.smoothness.Override(0.5f);
            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = p.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.25f); color.saturation.Override(-4f);
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        // ------------------------------------------------------------------ 재질

        static Material Lit(string name, Color c, float smooth = 0.25f, float metal = 0f, Color? emission = null)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            string path = Art + "/Materials/" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            // 인트로는 툰 셰이더로 그린다 (부드러운 단계 그림자 + 보랏빛 그늘 + 외곽선)
            var toon = Shader.Find("Dacapo/Toon");
            if (m == null) { m = new Material(toon); AssetDatabase.CreateAsset(m, path); }
            m.shader = toon;
            m.SetColor("_BaseColor", c);
            m.SetTexture("_BaseMap", null); m.SetTexture("_EmissionMap", null);
            m.SetColor("_EmissionColor", emission ?? Color.black);
            m.SetFloat("_OutlineWidth", 1.3f);
            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        static Material Unlit(string name, Color c, bool twoSided = false)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            string path = Art + "/Materials/" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Cull", twoSided ? 0f : 2f);
            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        /// <summary>투명 재질 (유리, 창 불빛). shader가 Lit이면 반사, Unlit이면 스스로 빛남</summary>
        static Material Transparent(string name, Color c, bool lit, float smooth = 0.9f)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            string path = Art + "/Materials/" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            if (lit) { m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f); }
            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        // ------------------------------------------------------------------ 조립 도구

        static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Transform Model(string pathInKenney, Transform parent, Vector3 pos, float yRot, Vector3 scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "/" + pathInKenney + ".fbx");
            if (prefab == null) { Debug.LogWarning("[Intro3D] 모델 없음: " + pathInKenney); return new GameObject("Missing_" + pathInKenney).transform; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
            go.transform.localScale = scale;
            return go.transform;
        }

        static Transform Model(string p, Transform parent, Vector3 pos, float yRot, float s) { return Model(p, parent, pos, yRot, Vector3.one * s); }

        static Transform Marker(string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.position = pos;
            return t;
        }

        static Light PointLight(string name, Transform parent, Vector3 pos, Color c, float range, float intensity, bool shadows = false)
        {
            var l = new GameObject(name, typeof(Light)).GetComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.transform.SetParent(parent, false);
            l.transform.localPosition = pos;
            return l;
        }

        static float R() { return (float)rnd.NextDouble(); }

        // ------------------------------------------------------------------ 하늘 · 거리

        // ------------------------------------------------------------------ 툰 · 하늘 · 구름 · 별똥별

        /// <summary>장면 안의 모든 불투명 URP Lit 재질(케니·쿼터니어스 모델이 가져온 것)을 같은 색·그림의 툰 재질로 바꾼다</summary>
        static void Toonify(Transform t)
        {
            var toon = Shader.Find("Dacapo/Toon");
            var map = new Dictionary<Material, Material>();
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
                var ms = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var src = ms[i];
                    if (src == null || src.shader == null || src.shader.name != "Universal Render Pipeline/Lit") continue;
                    if (src.GetFloat("_Surface") > 0.5f) continue;                      // 유리 같은 투명 재질은 그대로
                    if (!map.TryGetValue(src, out var dst))
                    {
                        string path = Art + "/Materials/Toon_" + src.name.Replace("/", "_") + ".mat";
                        dst = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (dst == null) { dst = new Material(toon); AssetDatabase.CreateAsset(dst, path); }
                        dst.shader = toon;
                        dst.SetColor("_BaseColor", src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white);
                        dst.SetTexture("_BaseMap", src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null);
                        dst.SetColor("_EmissionColor", src.IsKeywordEnabled("_EMISSION") && src.HasProperty("_EmissionColor") ? src.GetColor("_EmissionColor") : Color.black);
                        EditorUtility.SetDirty(dst);
                        map[src] = dst;
                    }
                    ms[i] = dst; changed = true;
                }
                if (changed) r.sharedMaterials = ms;
            }
        }

        static Material BuildNightSky(Camera cam)
        {
            string path = Art + "/Materials/NightSky.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Dacapo/NightSky")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Dacapo/NightSky");
            m.SetVector("_MoonDir", new Vector4(-0.45f, 0.42f, 0.78f, 0f));
            m.SetFloat("_Exposure", 0f);
            EditorUtility.SetDirty(m);
            RenderSettings.skybox = m;
            cam.clearFlags = CameraClearFlags.Skybox;
            return m;
        }

        /// <summary>그림 텍스처를 코드로 만들어 PNG로 저장한다 (알파 포함)</summary>
        static Texture2D MakeTex(string name, int w, int h, System.Func<float, float, Color> f, bool clamp = true)
        {
            System.IO.Directory.CreateDirectory(Art + "/Textures");
            string path = Art + "/Textures/" + name + ".png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            tex.SetPixels(px); tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true; imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; imp.mipmapEnabled = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Fbm(float x, float y) { return Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.1f + 5f, y * 2.1f) * 0.3f + Mathf.PerlinNoise(x * 4.3f, y * 4.3f + 9f) * 0.15f; }

        static Material GlowMat(string name, Texture tex, Color c)
        {
            string path = Art + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Dacapo/Glow");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.SetTexture("_MainTex", tex); m.SetColor("_Color", c);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>달빛을 받은 뭉게구름 몇 겹: 멀리 크게, 하늘 낮은 곳에 (천천히 흐른다)</summary>
        static List<Transform> BuildClouds()
        {
            var tex = MakeTex("CloudPuff", 256, 128, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f, dy = (v - 0.42f) * 2.6f;
                float shape = Mathf.Clamp01(1f - (dx * dx + dy * dy));
                float n = Fbm(u * 5f, v * 3f);
                float a = Mathf.SmoothStep(0.25f, 0.65f, shape * (0.55f + n * 0.9f));
                float top = Mathf.SmoothStep(0.3f, 0.9f, v);                    // 위쪽이 달빛에 밝다
                return new Color(0.55f + 0.45f * top, 0.5f + 0.42f * top, 0.75f + 0.25f * top, a);
            });
            var mat = Transparent("Cloud", new Color(0.48f, 0.42f, 0.7f, 0.55f), false);
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_Cull", 0f);
            var list = new List<Transform>();
            var group = new GameObject("Clouds").transform; group.SetParent(root, false);
            var r = new System.Random(5);
            for (int i = 0; i < 14; i++)
            {
                float az = (float)(-0.9 + 1.8 * r.NextDouble()) + (i % 2 == 0 ? 0f : Mathf.PI);   // 앞쪽 하늘과 뒤쪽 하늘
                float dist = 180f + 120f * (float)r.NextDouble();
                var p = new Vector3(Mathf.Sin(az) * dist, 45f + 70f * (float)r.NextDouble(), -Mathf.Cos(az) * dist);
                var q = Prim(PrimitiveType.Quad, "Cloud", group, p, new Vector3(110f + 90f * (float)r.NextDouble(), 40f + 25f * (float)r.NextDouble(), 1f), mat);
                q.rotation = Quaternion.LookRotation(p - new Vector3(0f, 10f, 5f));
                q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                list.Add(q);
            }
            return list;
        }

        /// <summary>
        /// 별똥별: 아주 밝은 심 + 빛무리 + 십자 반짝임(카메라를 본다), 길게 남는 빛의 리본 두 겹(넓은 금빛→연보라, 가는 흰 심),
        /// 지나간 자리에 흩날리는 금가루, 거리를 훑으며 그림자를 만드는 빛.
        /// </summary>
        static Transform BuildShootingStar(out Light light, out TrailRenderer ribbon, out TrailRenderer core, out ParticleSystem dust, out Transform glow, out Transform sparkle)
        {
            var soft = MakeTex("SoftGlow", 128, 128, (u, v) => { float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f; float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f); return new Color(1f, 1f, 1f, a); });
            var star4 = MakeTex("Sparkle4", 128, 128, (u, v) =>
            {
                float x = Mathf.Abs(u - 0.5f) * 2f, y = Mathf.Abs(v - 0.5f) * 2f;
                float cross = Mathf.Max(Mathf.Clamp01(1f - x / 0.06f) * Mathf.Clamp01(1f - y), Mathf.Clamp01(1f - y / 0.06f) * Mathf.Clamp01(1f - x));
                float core = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) / 0.25f);
                return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Pow(cross, 1.6f) + core * core));
            });
            var ribbonTex = MakeTex("RibbonFade", 64, 64, (u, v) => { float e = 1f - Mathf.Abs(v - 0.5f) * 2f; return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(e), 1.6f)); });

            var star = new GameObject("ShootingStar").transform; star.SetParent(root, false);
            star.position = new Vector3(14f, 72f, -60f);
            Prim(PrimitiveType.Sphere, "Core", star, Vector3.zero, Vector3.one * 0.55f, Unlit("StarHot", new Color(1f, 0.96f, 0.88f) * 24f)).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            glow = Prim(PrimitiveType.Quad, "Glow", star, Vector3.zero, Vector3.one * 7f, GlowMat("StarGlow", soft, new Color(1f, 0.82f, 0.55f, 1f) * 1.6f));
            sparkle = Prim(PrimitiveType.Quad, "Sparkle", star, Vector3.zero, Vector3.one * 5f, GlowMat("StarSparkle", star4, new Color(1f, 0.95f, 0.85f, 1f) * 2.2f));
            foreach (var q in new[] { glow, sparkle }) q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            ribbon = star.gameObject.AddComponent<TrailRenderer>();
            ribbon.time = 2.6f; ribbon.minVertexDistance = 0.25f; ribbon.textureMode = LineTextureMode.Stretch;
            ribbon.widthCurve = new AnimationCurve(new Keyframe(0f, 1.6f), new Keyframe(0.25f, 1.1f), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.92f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.72f, 0.45f), 0.25f), new GradientColorKey(new Color(0.72f, 0.6f, 1f), 0.7f), new GradientColorKey(new Color(0.45f, 0.4f, 0.9f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.3f), new GradientAlphaKey(0.25f, 0.75f), new GradientAlphaKey(0f, 1f) });
            ribbon.colorGradient = g;
            ribbon.sharedMaterial = GlowMat("StarRibbon", ribbonTex, Color.white * 1.4f);
            ribbon.shadowCastingMode = ShadowCastingMode.Off; ribbon.emitting = false;

            var coreGo = new GameObject("CoreTrail"); coreGo.transform.SetParent(star, false);
            core = coreGo.AddComponent<TrailRenderer>();
            core.time = 0.7f; core.minVertexDistance = 0.15f; core.textureMode = LineTextureMode.Stretch;
            core.widthCurve = new AnimationCurve(new Keyframe(0f, 0.32f), new Keyframe(1f, 0f));
            var g2 = new Gradient();
            g2.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.85f, 0.6f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            core.colorGradient = g2;
            core.sharedMaterial = GlowMat("StarCore", ribbonTex, Color.white * 3f);
            core.shadowCastingMode = ShadowCastingMode.Off; core.emitting = false;

            // 금가루: 지나간 길에 남아 천천히 떠돌다 반짝이며 사라진다
            var dustGo = new GameObject("GoldDust"); dustGo.transform.SetParent(star, false);
            dust = dustGo.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.duration = 10f; main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.86f, 0.55f), new Color(0.82f, 0.72f, 1f));
            main.gravityModifier = 0.015f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var em = dust.emission; em.rateOverTime = 0f; em.rateOverDistance = 10f; em.enabled = false;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.35f;
            var noise = dust.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.4f;
            var col = dust.colorOverLifetime; col.enabled = true;
            var cg = new Gradient();
            cg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.4f, 0.3f), new GradientAlphaKey(0.9f, 0.45f), new GradientAlphaKey(0.3f, 0.65f), new GradientAlphaKey(0.7f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = cg;
            var size = dust.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
            var pr = dustGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = GlowMat("StarDust", star4, Color.white * 1.8f);
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off;

            light = new GameObject("StarLight", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.84f, 0.62f); light.range = 38f; light.intensity = 0f;
            light.shadows = LightShadows.Soft; light.shadowStrength = 0.85f;
            light.transform.SetParent(star, false);
            return star;
        }

        static Material BuildSkyStars()
        {
            var mat = Unlit("SkyStars", Color.white * 2.2f, true);
            var verts = new List<Vector3>(); var tris = new List<int>();
            var r = new System.Random(11);
            for (int i = 0; i < 1100; i++)
            {
                float az = (float)r.NextDouble() * Mathf.PI * 2f;
                float el = Mathf.Lerp(10f, 88f, Mathf.Pow((float)r.NextDouble(), 0.7f)) * Mathf.Deg2Rad;
                var n = new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
                var c = n * 420f;
                float s = 0.35f + 1.4f * (float)(r.NextDouble() * r.NextDouble());
                var right = Vector3.Cross(Vector3.up, n).normalized; if (right.sqrMagnitude < 0.01f) right = Vector3.right;
                var up = Vector3.Cross(n, right).normalized;
                int b = verts.Count;
                verts.Add(c + (-right - up) * s); verts.Add(c + (right - up) * s); verts.Add(c + (right + up) * s); verts.Add(c + (-right + up) * s);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var mesh = new Mesh { name = "SkyStars" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            string path = Art + "/SkyStars.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("SkyStars", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
            return mat;
        }

        static void BuildStreet()
        {
            var street = new GameObject("Street").transform; street.SetParent(root, false);
            Prim(PrimitiveType.Cube, "Road", street, new Vector3(0f, -0.05f, StreetZ * 0.5f), new Vector3(240f, 0.1f, 7f), Lit("Asphalt", new Color(0.05f, 0.05f, 0.06f), 0.55f));
            var walk = Lit("Sidewalk", new Color(0.16f, 0.15f, 0.16f), 0.2f);
            Prim(PrimitiveType.Cube, "SidewalkN", street, new Vector3(0f, 0.05f, 1.25f), new Vector3(240f, 0.2f, 2.5f), walk);
            Prim(PrimitiveType.Cube, "SidewalkS", street, new Vector3(0f, 0.05f, StreetZ - 1.25f), new Vector3(240f, 0.2f, 2.5f), walk);
            Prim(PrimitiveType.Cube, "Ground", street, new Vector3(0f, -0.12f, -60f), new Vector3(400f, 0.1f, 400f), Lit("Ground", new Color(0.04f, 0.04f, 0.05f), 0.1f));
            var paint = Lit("RoadPaint", new Color(0.55f, 0.5f, 0.38f), 0.3f);
            for (int i = 0; i < 30; i++) Prim(PrimitiveType.Cube, "Lane", street, new Vector3(-110f + i * 8f, 0.005f, StreetZ * 0.5f), new Vector3(3f, 0.01f, 0.15f), paint);
            // 가로등 (양쪽 인도, 어긋나게)
            var lamp = Unlit("StreetLampGlow", new Color(1f, 0.8f, 0.55f) * 3f);
            for (int i = 0; i < 9; i++)
            {
                bool north = i % 2 == 0;
                float x = -48f + i * 12f;
                float z = north ? 2.0f : StreetZ - 2.0f;
                Model("Roads/light-curved", street, new Vector3(x, 0.15f, z), north ? 180f : 0f, 9f);
                var bulbPos = new Vector3(x, 5.9f, z + (north ? 1.6f : -1.6f));
                Prim(PrimitiveType.Sphere, "LampBulb", street, bulbPos, new Vector3(0.35f, 0.18f, 0.35f), lamp);
                PointLight("StreetLight", street, bulbPos + Vector3.down * 0.3f, new Color(1f, 0.75f, 0.45f), 13f, 2.6f);
            }
            // 전깃줄과 전봇대, 길 건너 이어진 전선
            var wire = Lit("Wire", new Color(0.03f, 0.03f, 0.03f), 0.2f);
            for (int i = 0; i < 5; i++)
            {
                float x = -40f + i * 20f + 4f;
                Prim(PrimitiveType.Cylinder, "Pole", street, new Vector3(x, 4.5f, 0.5f), new Vector3(0.18f, 4.5f, 0.18f), Lit("PoleWood", new Color(0.12f, 0.09f, 0.07f), 0.1f));
                var a = new Vector3(x, 8.6f, 0.5f); var b = new Vector3(x + 3f, 9.8f, StreetZ);
                for (int k = 0; k < 2; k++)
                {
                    var off = new Vector3(0f, -k * 0.35f, 0f);
                    var mid = (a + b) * 0.5f + off + Vector3.down * 0.6f;
                    Segment(street, a + off, mid, 0.025f, wire); Segment(street, mid, b + off, 0.025f, wire);
                }
                if (i < 4) { var c = new Vector3(x + 20f, 8.6f, 0.5f); var m2 = (a + c) * 0.5f + Vector3.down * 0.9f; Segment(street, a, m2, 0.025f, wire); Segment(street, m2, c, 0.025f, wire); }
            }
            Model("Roads/traffic-light", street, new Vector3(-26f, 0.15f, 2.2f), 90f, 9f);
            Model("Retro/detail-dumpster-closed", street, new Vector3(12f, 0.15f, 1.6f), 0f, 3.5f);
            Model("Retro/detail-bench", street, new Vector3(-30f, 0.15f, StreetZ - 1.4f), 180f, 3.5f);
        }

        static void Segment(Transform parent, Vector3 a, Vector3 b, float thick, Material mat)
        {
            var mid = (a + b) * 0.5f;
            var t = Prim(PrimitiveType.Cube, "Wire", parent, mid, new Vector3(thick, thick, (b - a).magnitude), mat);
            t.rotation = Quaternion.LookRotation(b - a);
        }

        // ------------------------------------------------------------------ 건물 줄

        static readonly string[] UpperFacades = { "building-window", "building-windows", "building-window-large", "building-window-balcony", "building-windows-sills", "building-window-wide" };
        static readonly string[] GroundFacades = { "building-door", "building-window-awnings", "building-window-large", "building-door-window", "building-window-door-window" };

        static void BuildRows()
        {
            var rows = new GameObject("Rows").transform; rows.SetParent(root, false);
            // 북쪽 줄: 앞면이 z=0, 거리(+z)를 본다. 아지트 건물은 x∈[-5.6, 5.6]
            float x = -BW;
            while (x > -90f) { int w = R() < 0.5f ? 2 : 3; x -= w * BW; Building(rows, x, 0f, w, 4 + (R() < 0.6f ? 1 : 0) + (R() < 0.2f ? 1 : 0), false); }
            x = BW;
            while (x < 90f) { int w = R() < 0.5f ? 2 : 3; Building(rows, x, 0f, w, 4 + (R() < 0.6f ? 1 : 0) + (R() < 0.2f ? 1 : 0), false); x += w * BW; }
            // 남쪽 줄: 앞면이 z=StreetZ, 거리(-z)를 본다
            x = -90f;
            while (x < 90f) { int w = R() < 0.5f ? 2 : 3; Building(rows, x, StreetZ, w, 4 + (R() < 0.5f ? 1 : 0) + (R() < 0.25f ? 1 : 0), true); x += w * BW; }
            // 뒤쪽 도심: 더 높은 건물 실루엣 (불 켜진 창 몇 개)
            var far = Lit("FarBuilding", new Color(0.05f, 0.05f, 0.07f), 0.1f);
            var winMat = Unlit("FarWindow", new Color(1f, 0.74f, 0.42f) * 2f);
            for (int i = 0; i < 40; i++)
            {
                bool northSide = i % 2 == 0;
                float bx = -150f + (i / 2) * 15f + R() * 6f;
                float bz = northSide ? -30f - R() * 60f : StreetZ + 30f + R() * 60f;
                float w = 10f + 10f * R(), h = 22f + 40f * R() * R();
                Prim(PrimitiveType.Cube, "FarBuilding", rows, new Vector3(bx, h * 0.5f, bz), new Vector3(w, h, w), far);
                float face = northSide ? bz + w * 0.5f + 0.05f : bz - w * 0.5f - 0.05f;
                for (int k = 0; k < h / 3.2f; k++)
                    for (int c = 0; c < 3; c++)
                        if (R() < 0.18f) Prim(PrimitiveType.Cube, "FarWindow", rows, new Vector3(bx + (c - 1) * w * 0.28f, 1.8f + k * 3.2f, face), new Vector3(1.4f, 1.6f, 0.1f), winMat);
            }
        }

        // ---- 쿼터니어스 Ultimate Textured Buildings (CC0): 거리 양쪽 건물 ----
        const string Quat = Art + "/Quaternius";
        const float QS = 2.5f;                       // 쿼터니어스 한 층(1.27) → 3.2m
        static readonly string[] QuatTall = { "4Story", "4Story_Center", "6Story_Stack", "4Story_Wide_2Doors", "4Story_Wide_2Doors_Roof", "3Story_Balcony", "4Story", "6Story_Stack", "3Story_Slim" };
        static readonly string[] QuatColors = { "Light", "Light2", "Red", "Yellow", "Blue", "Green", "Grey", "DarkBlue", "Dark", "DarkPurple" };
        static Texture2D windowEmission;

        // 아틀라스(4x4칸)에서 유리 칸(가로 2번째, 맨 아래 줄)만 따뜻하게 빛나게 하는 발광 그림
        static Texture2D WindowEmission()
        {
            if (windowEmission != null) return windowEmission;
            string path = Quat + "/Textures/WindowEmission.png";
            var tex = new Texture2D(32, 32, TextureFormat.RGB24, false);
            var px = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    px[y * 32 + x] = (x >= 8 && x < 16 && y < 16) ? Color.white : Color.black;   // 유리 칸 둘 (PNG 아래쪽 두 줄의 가로 2번째 칸)
            tex.SetPixels(px); tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            PointFilter(path);
            windowEmission = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            return windowEmission;
        }

        static void PointFilter(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            if (imp.filterMode != FilterMode.Point || imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed)
            {
                imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false; imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
        }

        /// <summary>색 아틀라스 재질. lit이면 유리 칸이 따뜻하게 빛난다 (불 켜진 집)</summary>
        static Material QuatMat(string color, bool lit)
        {
            string name = "Quat_" + color + (lit ? "_Lit" : "");
            if (mats.TryGetValue(name, out var m)) return m;
            string texPath = Quat + "/Textures/Texture_" + color + ".png";
            PointFilter(texPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            m = Lit(name, Color.white, 0.15f, 0f, lit ? new Color(1f, 0.7f, 0.38f) * 2.4f : (Color?)null);
            m.SetTexture("_BaseMap", tex);
            if (lit) m.SetTexture("_EmissionMap", WindowEmission());
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Building(Transform parent, float x0, float frontZ, int w, int floors, bool south)
        {
            // (모듈 건물 대신) 쿼터니어스 완성 건물을 앞면을 거리 쪽으로 이어 붙인다. w는 대략 폭(칸 수)
            float x = x0, end = x0 + w * BW;
            while (x < end - 0.5f)
            {
                string name = QuatTall[rnd.Next(QuatTall.Length)];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Quat + "/Buildings/" + name + ".fbx");
                if (prefab == null) break;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetParent(parent, false);
                go.transform.localScale = prefab.transform.localScale * QS;   // FBX 루트가 이미 가진 배율(cm→m)에 곱한다
                go.transform.localRotation = Quaternion.Euler(0f, south ? 180f : 0f, 0f) * go.transform.localRotation;
                var b = BoundsOf(go.transform);
                float width = b.size.x;
                if (x + width > end + 0.4f)
                {
                    // 남은 자리보다 넓으면 좁은 건물로 바꾸고, 그래도 넘치면 멈춘다 (옆 건물과 겹치지 않게)
                    Object.DestroyImmediate(go);
                    if (name == "3Story_Slim" || end - x < 2.6f) break;
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Quat + "/Buildings/3Story_Slim.fbx");
                    go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    go.transform.SetParent(parent, false);
                    go.transform.localScale = prefab.transform.localScale * QS;   // FBX 루트가 이미 가진 배율(cm→m)에 곱한다
                    go.transform.localRotation = Quaternion.Euler(0f, south ? 180f : 0f, 0f) * go.transform.localRotation;
                    b = BoundsOf(go.transform); width = b.size.x;
                    if (x + width > end + 0.4f) { Object.DestroyImmediate(go); break; }
                }
                // 앞면(창·문 쪽, 발코니 제외)을 거리선에 맞춘다
                float bodyFront = south ? -1.08f * QS : 1.08f * QS;
                go.transform.position = new Vector3(x + width * 0.5f - (b.center.x - go.transform.position.x), 0f, frontZ - bodyFront);
                bool lit = R() < 0.4f;
                var mat = QuatMat(QuatColors[rnd.Next(QuatColors.Length)], lit);
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++) ms[i] = mat;
                    r.sharedMaterials = ms;
                }
                x += width;
            }
        }

        /// <summary>모듈 창 구멍에 유리를 끼운다. lit이면 그중 하나에 따뜻한 불빛</summary>
        static void Glaze(Transform blk, string type, bool lit)
        {
            var glass = Lit("WindowGlassDark", new Color(0.05f, 0.07f, 0.12f), 0.92f);
            var warm = Unlit("WindowLit", new Color(1f, 0.72f, 0.42f) * 1.8f);
            var rects = new List<Rect>();
            switch (type)
            {
                case "building-window": case "building-window-wide": rects.Add(new Rect(-0.16f, 0.12f, 0.32f, 0.38f)); break;
                case "building-windows": case "building-windows-sills": rects.Add(new Rect(-0.38f, 0.12f, 0.3f, 0.38f)); rects.Add(new Rect(0.08f, 0.12f, 0.3f, 0.38f)); break;
                case "building-window-large": case "building-window-balcony": case "building-window-awnings": rects.Add(new Rect(-0.38f, 0.02f, 0.76f, 0.48f)); break;
                default: return;
            }
            int litIndex = lit ? rnd.Next(rects.Count) : -1;
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                var q = Prim(PrimitiveType.Quad, "Glass", blk, new Vector3(r.center.x, r.center.y, 0.41f), new Vector3(r.width, r.height, 1f), i == litIndex ? warm : glass, new Vector3(0f, 180f, 0f));
                q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------------ 아지트 건물 (5층에 복도와 방)

        sealed class Parts
        {
            public readonly List<Light> lights = new List<Light>();
            public readonly List<float> intensities = new List<float>();
            public Light doorLamp, bookLight;
            public Transform door, bookCover;
            public Collider knob;
            public Text sign;
            public readonly List<Transform> bookPages = new List<Transform>(), curtains = new List<Transform>(), papers = new List<Transform>();
            public Vector3 bookCenter, roomWindow, corridorWindow, doorCenter, roomCenter, corridorShellWindow;
        }

        static Parts BuildHideoutBuilding()
        {
            var parts = new Parts();
            var bld = new GameObject("HideoutBuilding").transform; bld.SetParent(root, false);
            // 아지트: 쿼터니어스 4층 건물 한 채를 그대로 세우고, 꼭대기층(4층) 안쪽에만 복도와 방을 짓는다.
            // 이 모델은 바깥면만 그려져 있어서 안에서는 벽이 보이지 않으므로, 안쪽 벽은 창 자리만 비워 따로 덧댄다.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Quat + "/Buildings/4Story_Center.fbx");
            var shell = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            shell.name = "HideoutShell";
            shell.transform.SetParent(bld, false);
            shell.transform.localScale = prefab.transform.localScale * QS;
            var b0 = BoundsOf(shell.transform);
            shell.transform.localScale = Vector3.Scale(shell.transform.localScale, new Vector3(HideoutW / b0.size.x, 1f, 1f));
            var bb = BoundsOf(shell.transform);
            shell.transform.position += new Vector3(HideoutX0 + HideoutW * 0.5f - bb.center.x, -bb.min.y, -1.08f * QS - shell.transform.position.z);
            // 아지트 겉껍데기는 외곽선(뒷면을 검게 그리는 패스)을 끈다: 안에서 보면 그 뒷면이 창과 벽을 검게 덮어 버린다
            const string hideoutMatPath = Art + "/Materials/Quat_Hideout.mat";
            AssetDatabase.DeleteAsset(hideoutMatPath);
            var mat = new Material(QuatMat(HideoutColor, false)) { name = "Quat_Hideout" };
            mat.SetShaderPassEnabled("SRPDefaultUnlit", false);
            AssetDatabase.CreateAsset(mat, hideoutMatPath);
            foreach (var r in shell.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = mat; r.sharedMaterials = ms; }
            float shellBack = BoundsOf(shell.transform).min.z;

            // 오른쪽 이웃 (아지트 칸의 나머지 절반)
            Neighbor(bld, "4Story", "Blue", HideoutX0 + HideoutW, BW * 2f - HideoutW, true);
            // 거리에서 안 보이는 뒤쪽 덩어리
            Prim(PrimitiveType.Cube, "HideoutBack", bld, new Vector3(HideoutX0 + HideoutW * 0.5f, 6f, shellBack - 2.9f), new Vector3(HideoutW, 12f, 5.8f), Lit("HideoutBackWall", HideoutWall * 0.7f, 0.1f));

            // 꼭대기층 창 찾기: 창을 높이별로 묶어 가장 위 줄. 왼쪽 창이 복도, 오른쪽 창이 방
            var glass = FindGlassRects(shell);
            var rows = new List<float>();
            foreach (var g in glass) { bool found = false; foreach (var y in rows) if (Mathf.Abs(y - g.center.y) < 0.6f) { found = true; break; } if (!found) rows.Add(g.center.y); }
            rows.Sort();
            float rowY = rows.Count > 0 ? rows[rows.Count - 1] : 10.4f;
            TopFloor = rowY - 1.45f;
            var rowWins = glass.FindAll(g => Mathf.Abs(g.center.y - rowY) < 0.6f);
            rowWins.Sort((p, q) => p.center.x.CompareTo(q.center.x));
            if (rowWins.Count < 2) Debug.LogWarning("[Intro3D] 꼭대기층 창을 두 개 찾지 못했습니다: " + rowWins.Count);
            Bounds corridorRect = rowWins.Count > 0 ? rowWins[0] : new Bounds(new Vector3(-4.45f, rowY, -0.19f), new Vector3(0.6f, 1.07f, 0f));
            Bounds roomRect = rowWins.Count > 1 ? rowWins[rowWins.Count - 1] : new Bounds(new Vector3(-1.15f, rowY, -0.19f), new Vector3(0.6f, 1.07f, 0f));
            // 안쪽 벽은 건물 가운데의 들어간 칸(유리보다 약 0.7m 뒤)보다 더 뒤에 두고, 창 자리는 유리까지 터널처럼 잇는다
            GlassZ = corridorRect.center.z;
            InteriorZ = GlassZ - 0.85f;
            Debug.Log("[Intro3D] 아지트 창 " + glass.Count + "개, 줄 " + rows.Count + "개, 꼭대기층 창 " + rowWins.Count + "개, 꼭대기층 바닥 " + TopFloor.ToString("F2") + ", 안쪽 벽 z " + InteriorZ.ToString("F2"));

            // 창 불빛 (밖에서만 보이는 면): 복도 창은 은은하게 늘 켜져 있고, 방 창은 별이 떨어지면 환해진다
            var roomGlow = Transparent("RoomWindowGlow", new Color(1f, 0.72f, 0.42f, 0f), false);
            var corridorGlow = Transparent("CorridorWindowGlow", new Color(1f, 0.82f, 0.6f, 0.38f), false);
            foreach (var w in new[] { corridorRect, roomRect })
            {
                bool corridor = w.center.x == corridorRect.center.x;
                var q = Prim(PrimitiveType.Quad, corridor ? "CorridorWindowGlow" : "RoomWindowGlow", bld, w.center + new Vector3(0f, 0f, 0.03f), new Vector3(w.size.x, w.size.y, 1f), corridor ? corridorGlow : roomGlow, new Vector3(0f, 180f, 0f));
                q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            parts.corridorShellWindow = corridorRect.center + new Vector3(0f, 0f, 0.05f);
            parts.corridorWindow = new Vector3(corridorRect.center.x, corridorRect.center.y, InteriorZ);
            parts.roomWindow = roomRect.center + new Vector3(0f, 0f, 0.05f);   // 별은 방 창으로 들어간다
            PointLight("FacadeFill", bld, new Vector3(HideoutX0 + HideoutW * 0.5f, rowY, 7.5f), new Color(1f, 0.72f, 0.5f), 13f, 1.2f);

            // 꼭대기층 바닥·천장과 거리 쪽 안쪽 벽 (창 두 자리만 비움)
            // 겉껍데기 바깥에 붙은 장식 돌·처마가 안으로 비치지 않게, 안쪽 벽은 건물 몸통 안쪽으로 한 뼘 들여 짓는다
            float x0 = InnerX0, x1 = InnerX1, zBack = shellBack + 0.6f;
            Prim(PrimitiveType.Cube, "TopFloorSlab", bld, new Vector3((x0 + x1) * 0.5f, TopFloor - 0.05f, (InteriorZ + zBack) * 0.5f), new Vector3(x1 - x0, 0.1f, InteriorZ - zBack), Lit("TopFloorPlate", new Color(0.24f, 0.22f, 0.2f), 0.45f));
            Prim(PrimitiveType.Cube, "TopFloorCeiling", bld, new Vector3((x0 + x1) * 0.5f, TopFloor + InnerH + 0.05f, (InteriorZ + zBack) * 0.5f), new Vector3(x1 - x0, 0.1f, InteriorZ - zBack), Lit("Ceiling", new Color(0.32f, 0.27f, 0.23f), 0.1f));
            InnerFrontWall(bld, x0, x1, new[] { corridorRect, roomRect });

            BuildCorridor(bld, parts, zBack);
            BuildRoom(bld, parts, zBack);
            return parts;
        }

        // 아지트는 아지트 칸(x∈[-5.6, 5.6])의 왼쪽 절반에 선다. 오른쪽 절반은 이웃 건물
        const float HideoutX0 = -BW, HideoutW = BW;
        const float InnerX0 = HideoutX0 + 0.5f, InnerX1 = HideoutX0 + HideoutW - 0.5f;   // 안쪽 벽 (겉껍데기 몸통 안)
        const float CorridorX1 = -3.4f;      // 복도 x∈[-5.1, -3.4], 방 x∈[-3.4, -0.5]
        const float InnerH = 2.8f;           // 꼭대기층 안쪽 높이 (쿼터니어스 한 층 ≈ 2.94m)
        static float InteriorZ = -1.0f;      // 거리 쪽 안쪽 벽 안면 (창 위치에 맞춰 다시 정한다)
        static float GlassZ = -0.19f;        // 겉껍데기 꼭대기층 유리 면
        static Vector3 WallScale { get { return new Vector3(F, InnerH / 12.9f, F); } }

        /// <summary>정해진 쿼터니어스 건물 하나를 폭에 맞춰 세운다 (앞면 z=0)</summary>
        static void Neighbor(Transform parent, string name, string color, float x0, float width, bool lit)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Quat + "/Buildings/" + name + ".fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "Neighbor_" + name;
            go.transform.SetParent(parent, false);
            go.transform.localScale = prefab.transform.localScale * QS;
            var b0 = BoundsOf(go.transform);
            go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(width / b0.size.x, 1f, 1f));
            var b = BoundsOf(go.transform);
            go.transform.position += new Vector3(x0 + width * 0.5f - b.center.x, -b.min.y, -1.08f * QS - go.transform.position.z);
            var mat = QuatMat(color, lit);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = mat; r.sharedMaterials = ms; }
        }

        /// <summary>거리 쪽 벽의 안쪽 면: 창 자리만 비운 회벽 (겉껍데기는 바깥면만 있어서 안에서 보면 뚫려 있다)</summary>
        static void InnerFrontWall(Transform bld, float x0, float x1, Bounds[] wins)
        {
            var paint = Lit("InnerWall", new Color(0.55f, 0.5f, 0.42f), 0.15f);
            var trim = Lit("WindowFrame", HideoutTrim * 0.8f, 0.35f);
            const float d = 0.08f;
            float z = InteriorZ + d * 0.5f, top = TopFloor + InnerH;
            float winBot = wins[0].min.y, winTop = wins[0].max.y;
            Prim(PrimitiveType.Cube, "InnerFrontLow", bld, new Vector3((x0 + x1) * 0.5f, (TopFloor + winBot) * 0.5f, z), new Vector3(x1 - x0, winBot - TopFloor, d), paint);
            Prim(PrimitiveType.Cube, "InnerFrontHigh", bld, new Vector3((x0 + x1) * 0.5f, (winTop + top) * 0.5f, z), new Vector3(x1 - x0, top - winTop, d), paint);
            float prev = x0;
            var sorted = new List<Bounds>(wins); sorted.Sort((p, q) => p.center.x.CompareTo(q.center.x));
            foreach (var w in sorted)
            {
                if (w.min.x - prev > 0.01f) Prim(PrimitiveType.Cube, "InnerFrontPier", bld, new Vector3((prev + w.min.x) * 0.5f, (winBot + winTop) * 0.5f, z), new Vector3(w.min.x - prev, winTop - winBot, d), paint);
                // 창 자리: 안쪽 벽에서 유리까지 이어지는 창 터널 (위·아래·양옆) + 안쪽 창턱
                float tz = (InteriorZ + GlassZ) * 0.5f, tl = GlassZ - 0.02f - InteriorZ;
                Prim(PrimitiveType.Cube, "RevealTop", bld, new Vector3(w.center.x, winTop + 0.04f, tz), new Vector3(w.size.x + 0.16f, 0.08f, tl), paint);
                Prim(PrimitiveType.Cube, "RevealBottom", bld, new Vector3(w.center.x, winBot - 0.04f, tz), new Vector3(w.size.x + 0.16f, 0.08f, tl), trim);
                Prim(PrimitiveType.Cube, "RevealLeft", bld, new Vector3(w.min.x - 0.04f, (winBot + winTop) * 0.5f, tz), new Vector3(0.08f, winTop - winBot, tl), paint);
                Prim(PrimitiveType.Cube, "RevealRight", bld, new Vector3(w.max.x + 0.04f, (winBot + winTop) * 0.5f, tz), new Vector3(0.08f, winTop - winBot, tl), paint);
                Prim(PrimitiveType.Cube, "InnerSill", bld, new Vector3(w.center.x, winBot - 0.03f, InteriorZ - 0.08f), new Vector3(w.size.x + 0.3f, 0.05f, 0.22f), trim);
                prev = w.max.x;
            }
            if (x1 - prev > 0.01f) Prim(PrimitiveType.Cube, "InnerFrontPier", bld, new Vector3((prev + x1) * 0.5f, (winBot + winTop) * 0.5f, z), new Vector3(x1 - prev, winTop - winBot, d), paint);
        }


        /// <summary>쿼터니어스 건물에서 거리 쪽 창(아틀라스의 유리 칸을 쓰는 면)을 찾아 창마다 하나의 상자로 묶는다</summary>
        static List<Bounds> FindGlassRects(GameObject go)
        {
            var result = new List<Bounds>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null) continue;
                var v = mesh.vertices; var uv = mesh.uv; var tri = mesh.triangles; var tr = mf.transform;
                if (uv == null || uv.Length != v.Length) continue;
                for (int pass = 0; pass < 2 && result.Count == 0; pass++)
                {
                    float vMin = pass == 0 ? 0f : 0.5f;
                    for (int i = 0; i < tri.Length; i += 3)
                    {
                        var c = (uv[tri[i]] + uv[tri[i + 1]] + uv[tri[i + 2]]) / 3f;
                        if (c.x < 0.25f || c.x > 0.5f || c.y < vMin || c.y > vMin + 0.5f) continue;
                        Vector3 a = tr.TransformPoint(v[tri[i]]), b = tr.TransformPoint(v[tri[i + 1]]), d = tr.TransformPoint(v[tri[i + 2]]);
                        var n = Vector3.Cross(b - a, d - a).normalized;
                        if (n.z < 0.7f) continue;                                   // 거리(+z) 쪽 면만
                        var tb = new Bounds(a, Vector3.zero); tb.Encapsulate(b); tb.Encapsulate(d);
                        bool merged = false;
                        for (int k = 0; k < result.Count; k++)
                        {
                            var e = result[k]; e.Expand(0.24f);
                            if (e.Intersects(tb)) { var m = result[k]; m.Encapsulate(tb); result[k] = m; merged = true; break; }
                        }
                        if (!merged) result.Add(tb);
                    }
                }
            }
            // 이어진 조각끼리 한 번 더 합친다 (창 하나는 유리 네 장이 7cm 틈으로 나뉘어 있어 양쪽 12cm까지 붙인다)
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < result.Count; i++)
                    for (int k = result.Count - 1; k > i; k--)
                    {
                        var e = result[i]; e.Expand(0.24f);
                        if (e.Intersects(result[k])) { var m = result[i]; m.Encapsulate(result[k]); result[i] = m; result.RemoveAt(k); }
                    }
            result.RemoveAll(r => r.size.x < 0.4f || r.size.y < 0.5f);
            return result;
        }

        // 아지트 건물 색 (쿼터니어스 아틀라스). 5층 바깥벽도 이 색에 맞춘다
        const string HideoutColor = "Red";
        static readonly Color HideoutWall = new Color(0.78f, 0.46f, 0.36f);      // 아래층 벽돌과 이어지는 따뜻한 회벽 (달빛 아래서도 붉게 보이도록 조금 밝게)
        static readonly Color HideoutTrim = new Color(0.37f, 0.27f, 0.23f);      // 처마·띠 (5f453a)

        static void BuildCorridor(Transform bld, Parts parts, float zBack)
        {
            var cor = new GameObject("CorridorTop").transform; cor.SetParent(bld, false);
            cor.localPosition = new Vector3(0f, TopFloor, 0f);
            // 복도: x∈[-5.6, -3.4], z∈[zBack, InteriorZ]. 거리 쪽 끝에 창, 오른쪽 벽에 아지트 방 문
            float xl = InnerX0, xr = CorridorX1, cx = (xl + xr) * 0.5f, len = InteriorZ - zBack, zc = (InteriorZ + zBack) * 0.5f;
            var wallPaint = Lit("CorridorWall", new Color(0.55f, 0.5f, 0.42f), 0.15f);
            Prim(PrimitiveType.Cube, "CorridorFloor", cor, new Vector3(cx, 0.01f, zc), new Vector3(xr - xl, 0.02f, len), Lit("CorridorFloor", new Color(0.24f, 0.22f, 0.2f), 0.45f));
            // 왼쪽 벽: 이웃집 문 하나
            Prim(PrimitiveType.Cube, "CorridorWallL", cor, new Vector3(xl + 0.05f, InnerH * 0.5f, zc), new Vector3(0.1f, InnerH, len), wallPaint);
            var other = Model("Furniture/doorwayFront", cor, new Vector3(xl + 0.12f, 0f, InteriorZ - 2.4f), 90f, WallScale);
            Rewood(other);
            Prim(PrimitiveType.Cube, "CorridorEnd", cor, new Vector3(cx, InnerH * 0.5f, zBack - 0.05f), new Vector3(xr - xl, InnerH, 0.1f), wallPaint);
            Prim(PrimitiveType.Cube, "Baseboard", cor, new Vector3(xl + 0.12f, 0.06f, zc), new Vector3(0.04f, 0.12f, len), Lit("Baseboard", new Color(0.2f, 0.13f, 0.08f), 0.3f));
            // 천장 등: 따뜻하지만 흐릿하게, 첫 등은 가끔 깜빡임
            var fixture = Unlit("CorridorLamp", new Color(1f, 0.85f, 0.65f) * 2f);
            for (int i = 0; i < 3; i++)
            {
                float z = InteriorZ - 0.9f - i * (len - 1.4f) * 0.5f;
                Prim(PrimitiveType.Cube, "CeilingLamp", cor, new Vector3(cx, InnerH - 0.04f, z), new Vector3(0.4f, 0.05f, 0.4f), fixture);
                AddLight(parts, PointLight("CorridorLight" + i, cor, new Vector3(cx, InnerH - 0.35f, z), new Color(1f, 0.8f, 0.6f), 4f, i == 0 ? 0.9f : 0.6f));
            }
        }

        static void Rewood(Transform t)
        {
            var doorWood = Lit("DoorWood", new Color(0.3f, 0.16f, 0.08f), 0.35f);
            var trim = Lit("WoodTrim", new Color(0.42f, 0.27f, 0.14f), 0.3f);
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue;
                    string n = ms[i].name;
                    if (n.StartsWith("carpetWhite") || n.StartsWith("_defaultMat")) ms[i] = doorWood;
                    else if (n.StartsWith("wood")) ms[i] = trim;
                    else if (n.StartsWith("glass")) ms[i] = Transparent("FrostedGlass", new Color(1f, 0.82f, 0.58f, 0.85f), true);   // 불투명 간유리 (뚫린 구멍처럼 보이지 않게)
                }
                r.sharedMaterials = ms;
            }
        }

        static void AddLight(Parts parts, Light l) { parts.lights.Add(l); parts.intensities.Add(l.intensity); }

        static void BuildRoom(Transform bld, Parts parts, float zBack)
        {
            // 방: x∈[-3.4, 0], z∈[zBack, InteriorZ]. 가구는 아직 없음 (실내 에셋을 가져오면 채운다). 빛만 따뜻하게
            var room = new GameObject("RoomTop").transform; room.SetParent(bld, false);
            room.localPosition = new Vector3(CorridorX1, TopFloor, InteriorZ);   // 방 기준점: 복도와 맞닿은 벽, 거리 쪽 모서리
            float w = InnerX1 - CorridorX1, depth = InteriorZ - zBack;
            parts.roomCenter = room.TransformPoint(new Vector3(w * 0.5f, 1.4f, -depth * 0.5f));

            // 복도 쪽 벽: 앞쪽 칸에 문 (가구 키트 벽 한 칸 = 2.8m)
            var doorwayWall = Model("Furniture/wallDoorway", room, Vector3.zero, 90f, WallScale);
            Rewood(doorwayWall);
            var doorway = Model("Furniture/doorwayFront", room, new Vector3(0f, 0f, -0.72f), 90f, WallScale);
            Rewood(doorway);
            parts.door = doorway.Find("door") ?? doorway;
            var db = BoundsOf(parts.door);
            parts.doorCenter = new Vector3(room.position.x, TopFloor + 1.2f, db.center.z);
            var brass = Lit("Brass", new Color(0.85f, 0.62f, 0.28f), 0.7f, 0.9f, Color.black);
            // 문고리: 경첩 반대편 끝, 복도 쪽 면
            float hingeZ = parts.door.position.z;
            float knobZ = Mathf.Abs(db.max.z - hingeZ) > Mathf.Abs(db.min.z - hingeZ) ? db.max.z - 0.12f : db.min.z + 0.12f;
            var knob = Prim(PrimitiveType.Sphere, "Knob", parts.door, Vector3.zero, Vector3.one, brass, null, true);
            knob.position = new Vector3(db.min.x - 0.05f, TopFloor + 0.95f, knobZ);
            knob.localScale = Vector3.Scale(Vector3.one * 0.085f, new Vector3(1f / parts.door.lossyScale.x, 1f / parts.door.lossyScale.y, 1f / parts.door.lossyScale.z));
            parts.knob = knob.GetComponent<Collider>();
            var knob2 = Prim(PrimitiveType.Sphere, "KnobInside", parts.door, Vector3.zero, Vector3.one, brass);
            knob2.position = new Vector3(db.max.x + 0.05f, TopFloor + 0.95f, knobZ);
            knob2.localScale = knob.localScale;

            // 나머지 벽: 복도 쪽 벽의 뒤 구간, 뒷벽, 오른쪽 벽
            var paneling = Lit("WallWood", new Color(0.34f, 0.2f, 0.11f), 0.2f);
            float restLen = depth - 2.8f;
            if (restLen > 0.01f) Prim(PrimitiveType.Cube, "WallL_Back", room, new Vector3(0.05f, InnerH * 0.5f, -2.8f - restLen * 0.5f), new Vector3(0.1f, InnerH, restLen), paneling);
            Prim(PrimitiveType.Cube, "WallBack", room, new Vector3(w * 0.5f, InnerH * 0.5f, -depth + 0.05f), new Vector3(w, InnerH, 0.1f), paneling);
            Prim(PrimitiveType.Cube, "WallR", room, new Vector3(w - 0.05f, InnerH * 0.5f, -depth * 0.5f), new Vector3(0.1f, InnerH, depth), paneling);
            Prim(PrimitiveType.Cube, "RoomFloor", room, new Vector3(w * 0.5f, 0.012f, -depth * 0.5f), new Vector3(w, 0.024f, depth), Lit("FloorWood", new Color(0.36f, 0.22f, 0.12f), 0.35f));
            // 방 불빛: 별이 떨어지면 켜진다 (창 밖에서 보이는 따뜻한 빛)
            AddLight(parts, PointLight("RoomLight", room, new Vector3(w * 0.6f, InnerH - 0.5f, -1.2f), new Color(1f, 0.72f, 0.45f), 6f, 1.4f));
            AddLight(parts, PointLight("RoomWindowLight", room, new Vector3(w - 1.2f, 1.6f, -0.6f), new Color(1f, 0.78f, 0.5f), 3.5f, 1.1f));

            // 문 위 DaCapo 명패 (복도 쪽)
            Prim(PrimitiveType.Cube, "NamePlate", room, new Vector3(-0.06f, 2.3f, -1.4f), new Vector3(0.04f, 0.28f, 1.0f), Lit("SignWood", new Color(0.36f, 0.22f, 0.12f), 0.3f));
            var canvasGo = new GameObject("SignCanvas", typeof(Canvas));
            canvasGo.transform.SetParent(room, false);
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var crt = (RectTransform)canvasGo.transform;
            crt.sizeDelta = new Vector2(400f, 110f); crt.localScale = Vector3.one * 0.0023f;
            crt.position = room.TransformPoint(new Vector3(-0.09f, 2.3f, -1.4f));
            crt.rotation = Quaternion.Euler(0f, 90f, 0f);
            var textGo = new GameObject("SignText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(canvasGo.transform, false);
            var trt = (RectTransform)textGo.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            parts.sign = textGo.GetComponent<Text>();
            parts.sign.text = "DaCapo"; parts.sign.fontSize = 84; parts.sign.alignment = TextAnchor.MiddleCenter;
            parts.sign.color = new Color(1f, 0.85f, 0.55f);
            parts.sign.horizontalOverflow = HorizontalWrapMode.Overflow; parts.sign.verticalOverflow = VerticalWrapMode.Overflow;
            parts.doorLamp = PointLight("NamePlateLamp", room, new Vector3(-0.4f, 2.55f, -1.4f), new Color(1f, 0.76f, 0.48f), 2.6f, 0f);
            parts.bookCenter = parts.roomCenter;
        }

        static Bounds BoundsOf(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

    }
}
