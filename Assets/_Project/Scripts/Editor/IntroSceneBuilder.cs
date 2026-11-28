using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// Dacapo > UI > Build Intro Scene : 타이틀 인트로 씬(Scenes/Title.unity)을 새로 조립한다. (지침서: docs/intro-dev-guide.md)
    /// 밤거리(KayKit City Builder Bits) + 가장 높은 건물 옥상의 옥탑 아지트(Tiny Treats 벽 모듈) + 밤하늘 + 별똥별.
    /// 단위는 1유닛 = 1m. 팩 배율: KayKit 도시 × 4.3, Tiny Treats·KayKit 가구 × 0.72.
    /// 카메라·별 지점은 씬의 빈 오브젝트(CameraPoints 아래)라서 씬에서 직접 옮겨 다듬을 수 있다.
    /// "Rebuild Intro (keep camera points)" 는 이미 있는 지점 위치를 그대로 살린다.
    /// </summary>
    public static class IntroSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Title.unity";
        const string GameScene = "Assets/_Project/Scenes/ItemShowcase.unity";
        const string Art = "Assets/_Project/Art/Intro";
        const string Packs = Art + "/Packs";
        const string Gen = Art + "/Generated";

        public const float City = 4.3f;     // KayKit City Builder Bits → m
        public const float Inn = 0.72f;     // Tiny Treats · KayKit Furniture → m
        public const float Module = 2f * Inn;   // 벽 모듈 한 칸 폭 1.44m
        public const float WallH = 4f * Inn;    // 벽 높이 2.88m
        const float StreetN = 0f, StreetS = 16f, RoadZ = 8f;
        const float StreetCamX = 3.6f - 9f;   // 첫 장면 카메라 x (아지트 방 창 x - 9)

        static Transform root, pointsRoot;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Vector3> keptPoints = new Dictionary<string, Vector3>();
        static System.Random rnd;

        public static readonly Color FogNight = new Color(0.10f, 0.08f, 0.18f);
        public static readonly Color Warm = new Color(1f, 0.72f, 0.45f);

        [MenuItem("Dacapo/UI/Build Intro Scene")]
        public static void Build() { BuildInternal(false); }

        [MenuItem("Dacapo/UI/Rebuild Intro (keep camera points)")]
        public static void Rebuild() { BuildInternal(true); }

        public static void BuildInternal(bool keepPoints)
        {
            keptPoints.Clear();
            if (keepPoints && System.IO.File.Exists(ScenePath))
            {
                var s = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var pr = GameObject.Find("CameraPoints");
                if (pr != null) foreach (Transform t in pr.transform) keptPoints[t.name] = t.position;
            }
            System.IO.Directory.CreateDirectory(Gen);
            mats.Clear();
            rnd = new System.Random(7);
            int rendererIndex = EnsureRenderer3D();
            var profile = EnsureVolumeProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            root = new GameObject("Intro").transform;
            pointsRoot = new GameObject("CameraPoints").transform;

            // 카메라
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 55f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 900f; cam.allowHDR = true;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.SetRenderer(rendererIndex); camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var vol = new GameObject("PostProcess", typeof(Volume)).GetComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile; vol.transform.SetParent(root);

            // 빛 (지침서 3.4)
            var moon = new GameObject("Moonlight", typeof(Light)).GetComponent<Light>();
            moon.type = LightType.Directional; moon.color = new Color(0.55f, 0.6f, 1f); moon.intensity = 0.35f;
            moon.shadows = LightShadows.Soft; moon.shadowStrength = 0.8f;
            moon.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
            moon.transform.SetParent(root);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.20f, 0.38f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.12f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.05f, 0.08f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.012f; RenderSettings.fogColor = FogNight;

            var skyMat = BuildNightSky(cam);
            var skyStarMat = BuildSkyStars();
            var clouds = BuildClouds();
            BuildMoon();

            BuildStreet();
            var hide = BuildRows();
            var hideout = BuildRooftopHideout(hide);

            var star = BuildShootingStar(out var starLight, out var trail, out var coreTrail, out var dust, out var glow, out var sparkle);

            // 지점 (씬에서 옮겨 다듬을 수 있다)
            var win = hideout.roomWindow;
            var h = hideout;
            // 샷 1: 길 건너 인도에서 올려다본다. 옥탑 방 창이 화면 오른쪽 아래에 오게.
            var camStreet = Point("Cam_01_Street", new Vector3(win.x - 9f, 1.6f, StreetS - 2.2f));
            var lookSky = Point("Look_01_Sky", win + new Vector3(-7.5f, 4.5f, -2f));
            // 별: 화면 왼쪽 밖 높은 하늘 → 화면 위쪽을 가로질러(거리 위, 옥탑 앞) → 방 창 앞 → 유리 뒤
            var viewRot = Quaternion.LookRotation(lookSky.position - camStreet.position, Vector3.up);
            var fromDefault = camStreet.position + viewRot * (Quaternion.Euler(-16f, -64f, 0f) * Vector3.forward) * 150f;
            var bendDefault = win + new Vector3(-9f, 9f, 5f);
            var starFrom = Point("Star_From", fromDefault);
            var starBend = Point("Star_Bend", bendDefault);
            var starWindow = Point("Star_Window", win + new Vector3(0f, 0f, 0.5f));
            var starInside = Point("Star_Inside", win + new Vector3(0f, 0f, -0.7f));
            star.position = starFrom.position;
            // 샷 2~3: 길에서 떠올라 복도 창을 지나 화분으로
            var cw = h.corridorWindow;
            var camRiseA = Point("Cam_02_RiseA", new Vector3(cw.x - 2.2f, cw.y - 4.5f, StreetS - 5.5f));
            var camRiseB = Point("Cam_02_RiseB", cw + new Vector3(0f, 0.05f, 1.6f));
            var camInside = Point("Cam_02_Inside", cw + new Vector3(0.05f, -0.05f, -0.6f));
            var plantFocus = Point("Plant_Focus", h.L(0.6f, 1.2f, -1.1f));          // 잎이 모인 높이
            var camPlant = Point("Cam_03_Plant", h.L(1.4f, 1.48f, -0.8f));
            // 샷 4~5: 엘마의 눈(손 뒤) → 오른쪽 방문
            var camElma = Point("Cam_04_Elma", h.L(0.98f, 1.42f, -0.99f));   // 잎 가까이 (약 0.45m) — 엘마가 내려다보는 눈
            var camDoor = Point("Cam_05_Door", h.L(0.3f, 1.38f, -1.5f * Module));     // 문 한가운데 정면, 문 전체와 명패가 다 들어오는 거리
            var lookDoor = Point("Look_05_Door", h.L(2f * Module - 0.04f, 1.27f, -1.5f * Module));
            // 샷 6~7: 문지방 → 방 안 → 책상
            var camThreshold = Point("Cam_06_Threshold", h.L(2f * Module + 0.15f, 1.52f, -1.5f * Module));
            var camRoom = Point("Cam_06_Room", h.L(3.9f, 1.5f, -2.5f));
            var lookRoom = Point("Look_06_Room", h.L(6.1f, 0.9f, -3.6f));
            var camDesk = Point("Cam_07_Desk", h.L(6.85f, 1.45f, -2.05f));
            var lookBook = Point("Look_07_Book", h.bookOpen.position + Vector3.up * 0.03f);
            var camLean = Point("Cam_07_Lean", h.L(7.25f, 1.25f, -1.6f));

            var dir = new GameObject("IntroDirector").AddComponent<IntroDirector>();
            dir.cam = cam;
            dir.star = star; dir.starLight = starLight; dir.starTrail = trail; dir.starCoreTrail = coreTrail; dir.starDust = dust;
            dir.starGlow = glow; dir.starSparkle = sparkle;
            dir.skyMaterial = skyMat; dir.skyStarMaterial = skyStarMat; dir.clouds = clouds.ToArray();
            dir.camStreet = camStreet; dir.lookSky = lookSky;
            dir.starFrom = starFrom; dir.starBend = starBend; dir.starWindow = starWindow; dir.starInside = starInside;
            dir.roomLights = h.roomLights.ToArray(); dir.roomLightIntensity = h.roomLightIntensity.ToArray();
            dir.roomGlowMaterial = h.roomGlow;
            dir.fogNight = FogNight;
            dir.camRiseA = camRiseA; dir.camRiseB = camRiseB; dir.camInside = camInside; dir.corridorWindow = Point("Look_02_CorridorWindow", cw);
            dir.plant = h.plant; dir.plantFocus = plantFocus; dir.camPlant = camPlant; dir.hand = h.hand; dir.camElma = camElma;
            dir.camDoor = camDoor; dir.lookDoor = lookDoor; dir.door = h.door; dir.doorCollider = h.doorCollider; dir.doorLight = h.doorLight; dir.doorGapMaterial = h.doorGap;
            dir.camThreshold = camThreshold; dir.camRoom = camRoom; dir.lookRoom = lookRoom; dir.camDesk = camDesk; dir.lookBook = lookBook; dir.camLean = camLean;
            dir.bookOpen = h.bookOpen; dir.bookLight = h.bookLight; dir.bookDust = h.bookDust;
            dir.curtains = h.curtains.ToArray();
            dir.volume = vol;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(GameScene, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath && s.path != GameScene) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[Intro] 인트로 씬 조립 완료: " + ScenePath + " (아지트 방 창 " + win.ToString("F2") + ")");
        }

        // ------------------------------------------------------------------ 렌더러 · 후처리

        static int EnsureRenderer3D()
        {
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            const string path = "Assets/Settings/Renderer3D.asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null) { data = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(data, path); AssetDatabase.SaveAssets(); }
            // 포인트 라이트가 많으므로 Forward+, 모서리를 또렷하게 하는 SSAO
            if (data.renderingMode != RenderingMode.ForwardPlus) { data.renderingMode = RenderingMode.ForwardPlus; EditorUtility.SetDirty(data); }
            bool hasSsao = false;
            foreach (var f in data.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion) hasSsao = true;
            if (!hasSsao)
            {
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ssao, data);
                var dso = new SerializedObject(data);
                var feats = dso.FindProperty("m_RendererFeatures");
                feats.InsertArrayElementAtIndex(feats.arraySize);
                feats.GetArrayElementAtIndex(feats.arraySize - 1).objectReferenceValue = ssao;
                var mapProp = dso.FindProperty("m_RendererFeatureMap");
                if (mapProp != null)
                {
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId);
                    mapProp.InsertArrayElementAtIndex(mapProp.arraySize);
                    mapProp.GetArrayElementAtIndex(mapProp.arraySize - 1).longValue = localId;
                }
                dso.ApplyModifiedPropertiesWithoutUndo();
                var sso = new SerializedObject(ssao);
                var inten = sso.FindProperty("m_Settings.Intensity"); if (inten != null) inten.floatValue = 0.6f;
                var rad = sso.FindProperty("m_Settings.Radius"); if (rad != null) rad.floatValue = 0.3f;
                sso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
            }
            var so = new SerializedObject(urp);
            var list = so.FindProperty("m_RendererDataList");
            var addShadow = so.FindProperty("m_AdditionalLightShadowsSupported");
            if (addShadow != null && !addShadow.boolValue) { addShadow.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(urp); }
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == data) { AssetDatabase.SaveAssets(); return i; }
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = data;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            AssetDatabase.SaveAssets();
            return list.arraySize - 1;
        }

        static VolumeProfile EnsureVolumeProfile()
        {
            string path = Gen + "/IntroVolume.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(0.9f); bloom.intensity.Override(0.8f); bloom.scatter.Override(0.7f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.82f));
            var tone = p.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
            var color = p.Add<ColorAdjustments>(true); color.postExposure.Override(0.2f); color.saturation.Override(10f);
            var vig = p.Add<Vignette>(true); vig.intensity.Override(0.25f); vig.smoothness.Override(0.5f);
            var dof = p.Add<DepthOfField>(true); dof.mode.Override(DepthOfFieldMode.Off);   // 실내 근접 샷에서만 켠다
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        // ------------------------------------------------------------------ 재질

        static Material MatAsset(string name, Shader shader)
        {
            string path = Gen + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            return m;
        }

        static Material Unlit(string name, Color c, bool twoSided = false)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            m = MatAsset(name, Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c); m.SetFloat("_Cull", twoSided ? 0f : 2f);
            EditorUtility.SetDirty(m); mats[name] = m; return m;
        }

        static Material LitColor(string name, Color c, float smooth = 0.15f)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            m = MatAsset(name, Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c); m.SetTexture("_BaseMap", null); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m); mats[name] = m; return m;
        }

        static Material Transparent(string name, Color c, bool lit, float smooth = 0.8f)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            m = MatAsset(name, Shader.Find(lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            if (lit) { m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f); }
            EditorUtility.SetDirty(m); mats[name] = m; return m;
        }

        /// <summary>팩 모델의 재질을 URP Lit 공유 재질로 바꾼다 (지침서 3.3). 유리는 투명, KayKit 건물은 lit이면 창이 따뜻하게 빛난다</summary>
        static void Restyle(GameObject go, string pack, bool litWindows = false)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    var src = ms[i]; if (src == null) continue;
                    string sn = src.name.Replace(" (Instance)", "");
                    if (sn.ToUpperInvariant().Contains("GLASS")) { ms[i] = Transparent("Glass", new Color(0.75f, 0.85f, 1f, 0.25f), true, 0.9f); continue; }
                    string key = pack + "_" + sn + (litWindows ? "_Lit" : "");
                    if (!mats.TryGetValue(key, out var m))
                    {
                        Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
                        if (tex == null) tex = src.mainTexture;
                        if (tex == null) tex = FindPackTexture(pack);
                        m = MatAsset(key, Shader.Find("Universal Render Pipeline/Lit"));
                        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
                        m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_Metallic", 0f);
                        if (litWindows)
                        {
                            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                            m.EnableKeyword("_EMISSION");
                            m.SetTexture("_EmissionMap", CityWindowMask()); m.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.3f) * 0.75f);
                        }
                        else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
                        EditorUtility.SetDirty(m); mats[key] = m;
                    }
                    ms[i] = m;
                }
                r.sharedMaterials = ms;
            }
        }

        static Texture FindPackTexture(string pack)
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Packs + "/" + pack }))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g));
            return null;
        }

        static Texture2D cityWindowMask;
        /// <summary>KayKit 도시 아틀라스(8x8칸)에서 창 유리 칸(가로 2번째, 맨 윗줄의 밝은 회색 칸 — 카메라에서 창으로 광선을 쏴서 확인함)만 흰색인 발광 마스크</summary>
        static Texture2D CityWindowMask()
        {
            if (cityWindowMask != null) return cityWindowMask;
            cityWindowMask = MakeTex("CityWindowMask", 64, 64, (u, v) => (u >= 0.125f && u < 0.25f && v >= 0.875f) ? Color.white : Color.black, true, false);
            return cityWindowMask;
        }

        // ------------------------------------------------------------------ 조립 도구

        static GameObject Pack(string path, Transform parent, Vector3 localPos, float yaw, float scale, string pack = null)
        {
            string full = Packs + "/" + path;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(full.EndsWith(".glb") ? full : full + ".fbx");
            if (prefab == null) { Debug.LogWarning("[Intro] 모델 없음: " + path); return new GameObject("Missing_" + path); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale * scale;
            Restyle(go, pack ?? path.Split('/')[0]);
            return go;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Transform Point(string name, Vector3 defaultPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(pointsRoot, false);
            t.position = keptPoints.TryGetValue(name, out var kept) ? kept : defaultPos;
            return t;
        }

        static Light PointLight(string name, Transform parent, Vector3 pos, Color c, float range, float intensity, bool shadows = false)
        {
            var l = new GameObject(name, typeof(Light)).GetComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.transform.SetParent(parent, false); l.transform.localPosition = pos;
            return l;
        }

        static float R() { return (float)rnd.NextDouble(); }

        // ------------------------------------------------------------------ 거리

        static void BuildStreet()
        {
            var street = new GameObject("Street").transform; street.SetParent(root, false);
            string C = "KayKit_CityBuilderBits/Models/";
            float tile = 2f * City;   // 8.6m
            // 땅 (멀리까지 비지 않게)
            Prim(PrimitiveType.Cube, "Ground", street, new Vector3(0f, -0.06f, RoadZ), new Vector3(500f, 0.1f, 500f), LitColor("Ground", new Color(0.09f, 0.085f, 0.1f), 0.1f));
            // 도로: road_straight를 x축으로 이어 붙임
            for (int i = -9; i <= 9; i++) Pack(C + "road_straight", street, new Vector3(i * tile, 0f, RoadZ), 90f, City);
            // 인도: base를 길쭉하게 (도로 가장자리 ~ 건물 앞면)
            float walkW = (StreetS - StreetN - tile) * 0.5f;   // 3.7m
            for (int i = -9; i <= 9; i++)
            {
                var n = Pack(C + "base", street, new Vector3(i * tile, 0f, StreetN + walkW * 0.5f), 0f, City);
                n.transform.localScale = Vector3.Scale(n.transform.localScale, new Vector3(1f, 1f, walkW / tile));
                var s = Pack(C + "base", street, new Vector3(i * tile, 0f, StreetS - walkW * 0.5f), 0f, City);
                s.transform.localScale = Vector3.Scale(s.transform.localScale, new Vector3(1f, 1f, walkW / tile));
            }
            // 가로등: 양쪽 인도, 팔이 도로 쪽으로
            for (int i = 0; i < 8; i++)
            {
                bool north = i % 2 == 0;
                float x = -44f + i * 12.5f;
                if (!north && Mathf.Abs(x - StreetCamX) < 9f) continue;   // 첫 장면 카메라 바로 위에 가로등 머리가 걸리지 않게
                float z = north ? StreetN + walkW - 0.5f : StreetS - walkW + 0.5f;
                Pack(C + "streetlight", street, new Vector3(x, 0f, z), north ? -90f : 90f, City);
                var bulb = new Vector3(x, 0.9f * City, z + (north ? 0.85f : -0.85f));
                Prim(PrimitiveType.Sphere, "LampBulb", street, bulb, Vector3.one * 0.22f, Unlit("LampBulb", new Color(1f, 0.82f, 0.55f) * 4f));
                PointLight("StreetLight", street, bulb + Vector3.down * 0.3f, new Color(1f, 0.78f, 0.5f), 11f, 3.2f, i % 4 == 0);
            }
            // 소품
            Pack(C + "trafficlight_C", street, new Vector3(30f, 0f, StreetN + walkW - 0.3f), -90f, City);
            Pack(C + "firehydrant", street, new Vector3(-4f, 0f, StreetN + 1.2f), 0f, City);
            Pack(C + "firehydrant", street, new Vector3(18f, 0f, StreetS - 1.2f), 0f, City);
            Pack(C + "dumpster", street, new Vector3(-21f, 0f, StreetN + 0.9f), 0f, City);
            Pack(C + "bench", street, new Vector3(8f, 0f, StreetS - 1.4f), 180f, City);
            Pack(C + "bench", street, new Vector3(-30f, 0f, StreetN + 1.4f), 0f, City);
            Pack(C + "trash_A", street, new Vector3(-19f, 0f, StreetN + 1.8f), 30f, City);
            Pack(C + "box_A", street, new Vector3(-22.5f, 0f, StreetN + 0.6f), 15f, City);
            Pack(C + "bush", street, new Vector3(12f, 0f, StreetN + 0.6f), 0f, City);
            Pack(C + "bush", street, new Vector3(-12f, 0f, StreetS - 0.6f), 0f, City);
            // 주차된 차 (도로 가장자리)
            string[] cars = { "car_sedan", "car_hatchback", "car_taxi", "car_stationwagon", "car_sedan" };
            float[] carX = { -26f, -11f, 13f, 24f, 38f };
            for (int i = 0; i < cars.Length; i++)
            {
                bool north = i % 2 == 0;
                Pack(C + cars[i], street, new Vector3(carX[i], 0.06f * City, north ? RoadZ - 2.6f : RoadZ + 2.6f), north ? 90f : -90f, City);
            }
        }

        static readonly string[] Buildings = { "building_A_withoutBase", "building_B_withoutBase", "building_C_withoutBase", "building_D_withoutBase", "building_E_withoutBase", "building_F_withoutBase", "building_G_withoutBase" };

        /// <summary>양쪽 건물 줄. 북쪽 줄 가운데(x=0 부근)에 아지트 건물(building_H)을 두고 그 건물을 돌려준다</summary>
        static GameObject BuildRows()
        {
            var rows = new GameObject("Rows").transform; rows.SetParent(root, false);
            string C = "KayKit_CityBuilderBits/Models/";
            // 아지트 건물: building_F (지붕이 폭 전체에 걸쳐 평평한 8.64m 건물, 높이 9.9m). 앞면을 거리선(z=0)에
            // (building_H는 오른쪽만 높은 두 덩어리라 옥탑이 허공에 걸쳐서 쓰지 않는다)
            var hide = PlaceBuilding(rows, C + "building_F_withoutBase", 0f, StreetN, false, false);
            var hb = BoundsOf(hide);
            float left = hb.min.x, right = hb.max.x;
            // 북쪽 줄: 아지트 양옆은 낮은 건물 (아지트가 우뚝 보이게)
            string prev = "";
            float x = right;
            while (x < 70f) { var b = PlaceBuilding(rows, C + PickBuilding(ref prev, x < right + 12f), x, StreetN, false, true, true); x = BoundsOf(b).max.x; }
            x = left;
            while (x > -70f) { var b = PlaceBuilding(rows, C + PickBuilding(ref prev, x > left - 12f), x, StreetN, false, true, false); x = BoundsOf(b).min.x; }
            // 남쪽 줄 (180도 돌려 거리를 본다)
            x = -70f;
            while (x < 70f) { var b = PlaceBuilding(rows, C + PickBuilding(ref prev, false), x, StreetS, true, true, true); x = BoundsOf(b).max.x; }
            // 먼 도심: 같은 건물을 크게, 안개 속 실루엣
            for (int i = 0; i < 14; i++)
            {
                string n = Buildings[rnd.Next(Buildings.Length)];
                float s = City * (1.6f + R() * 0.6f);
                var b = Pack(C + n, rows, new Vector3(-90f + i * 14f + R() * 4f, -0.1f * s, -30f - R() * 25f), R() < 0.5f ? 0f : 90f, s);
                b.name = "Far_" + n;
                R(); Restyle(b, "KayKit_CityBuilderBits", false);
                var c = Pack(C + Buildings[rnd.Next(Buildings.Length)], rows, new Vector3(-90f + i * 14f + R() * 4f, -0.1f * s, StreetS + 30f + R() * 25f), 180f, s);
                c.name = "Far_S";
                R(); Restyle(c, "KayKit_CityBuilderBits", false);
            }
            return hide;
        }

        static string PickBuilding(ref string prev, bool low)
        {
            string[] pool = low ? new[] { "building_A_withoutBase", "building_B_withoutBase" } : Buildings;
            string n;
            do n = pool[rnd.Next(pool.Length)]; while (n == prev);
            prev = n;
            return n;
        }

        /// <summary>건물 하나를 앞면이 거리선에 닿게 놓는다. edge는 붙여 놓을 x (toRight면 왼쪽 끝을, 아니면 오른쪽 끝을 edge에)</summary>
        static GameObject PlaceBuilding(Transform parent, string path, float edge, float frontZ, bool south, bool attach, bool toRight = true)
        {
            var go = Pack(path, parent, Vector3.zero, south ? 180f : 0f, City);
            go.transform.localPosition = new Vector3(0f, -0.1f * City, 0f);   // _withoutBase는 아래 0.1이 비어 있다
            var b = BoundsOf(go);
            float dx = !attach ? edge - b.center.x : (toRight ? edge - b.min.x : edge - b.max.x);
            float dz = south ? frontZ - b.min.z : frontZ - b.max.z;
            go.transform.localPosition += new Vector3(dx, 0f, dz);
            // 불 켜진 창: 건물 모델마다 유리에 쓰는 아틀라스 칸이 달라(차양·창틀과도 겹침) 지금은 끈다. 지침서 부록 B 참고
            R();
            Restyle(go, "KayKit_CityBuilderBits", false);
            return go;
        }

        // ------------------------------------------------------------------ 옥탑 아지트

        public sealed class Hideout
        {
            public Transform annex;
            public Vector3 roomWindow, corridorWindow;
            public readonly List<Light> roomLights = new List<Light>();
            public readonly List<float> roomLightIntensity = new List<float>();
            public Material roomGlow;
            public Transform door, plant, hand, bookOpen, nameSign;
            public Collider doorCollider;
            public Light doorLight, bookLight;
            public Material doorGap;
            public ParticleSystem bookDust;
            public readonly List<Transform> curtains = new List<Transform>();
            public Vector3 L(float x, float y, float z) { return annex.TransformPoint(new Vector3(x, y, z)); }
        }

        // 옥탑 바깥벽 색: 아래 건물(KayKit 빨간 벽돌)과 이어지게
        static readonly Color HideoutOuter = new Color(0.86f, 0.5f, 0.42f);
        static readonly Color HideoutTrim = new Color(0.42f, 0.22f, 0.18f);

        /// <summary>
        /// 아지트 건물 옥상에 Tiny Treats 벽 모듈로 옥탑을 짓는다 (지침서 4.2).
        /// 앞벽 6칸 [창S][벽][벽][창L][벽][창L], 왼쪽 2칸이 복도, 오른쪽 4칸이 방, 깊이 4칸.
        /// 옥탑 지역 좌표: x 0~8.64(왼→오), z 0(거리 쪽 앞면)~-5.76, y 0 = 바닥.
        /// </summary>
        static Hideout BuildRooftopHideout(GameObject building)
        {
            var h = new Hideout();
            var hb = BoundsOf(building);
            float roofY = RoofHeight(building, hb);
            var annex = new GameObject("RooftopHideout").transform; annex.SetParent(root, false);
            // 옥상 면과 바닥 윗면이 같은 높이면 깜빡이므로(z-fighting) 살짝 띄운다
            annex.position = new Vector3(hb.center.x - 3f * Module, roofY + 0.04f, StreetN);
            h.annex = annex;
            string W = "TinyTreats_BakeryInterior/Models/";
            string[] front = { "window_small", "straight", "straight", "window_large", "straight", "window_large" };
            const int Cols = 6, Depth = 4;
            // 바닥
            for (int i = 0; i < Cols; i++) for (int k = 0; k < Depth; k++)
                Pack(W + "floor_wood", annex, new Vector3((i + 0.5f) * Module, 0f, -(k + 0.5f) * Module), 0f, Inn);
            // 안쪽 벽 (_A: 회전 0이면 +z를 본다)
            GameObject corridorWindow = null;
            for (int i = 0; i < Cols; i++)
            {
                var p = new Vector3((i + 0.5f) * Module, 0f, 0f);
                Pack(W + "wall_modular_panelled_bakery_" + front[i] + "_A", annex, p, 180f, Inn);
                if (front[i] != "straight") { var wgo = Pack(W + front[i] + "_modular", annex, p, 180f, Inn); if (i == 0) corridorWindow = wgo; }
            }
            for (int k = 0; k < Depth; k++)
            {
                Pack(W + "wall_modular_panelled_bakery_straight_A", annex, new Vector3(0f, 0f, -(k + 0.5f) * Module), 90f, Inn);
                Pack(W + "wall_modular_panelled_bakery_straight_A", annex, new Vector3(Cols * Module, 0f, -(k + 0.5f) * Module), -90f, Inn);
            }
            for (int i = 0; i < Cols; i++) Pack(W + "wall_modular_panelled_bakery_straight_A", annex, new Vector3((i + 0.5f) * Module, 0f, -Depth * Module), 0f, Inn);
            // 바깥 껍데기 (_B는 _A의 거울상: 같은 자리·같은 회전이면 등을 맞대고 바깥을 본다). 아래 건물 벽돌색으로 물들인다
            var outer = new List<GameObject>();
            for (int i = 0; i < Cols; i++)
                outer.Add(Pack(W + "wall_modular_panelled_bakery_" + front[i] + "_B", annex, new Vector3((i + 0.5f) * Module, 0f, 0f), 180f, Inn));
            for (int k = 0; k < Depth; k++)
            {
                outer.Add(Pack(W + "wall_modular_panelled_bakery_straight_B", annex, new Vector3(0f, 0f, -(k + 0.5f) * Module), 90f, Inn));
                outer.Add(Pack(W + "wall_modular_panelled_bakery_straight_B", annex, new Vector3(Cols * Module, 0f, -(k + 0.5f) * Module), -90f, Inn));
            }
            for (int i = 0; i < Cols; i++) outer.Add(Pack(W + "wall_modular_panelled_bakery_straight_B", annex, new Vector3((i + 0.5f) * Module, 0f, -Depth * Module), 0f, Inn));
            foreach (var o in outer) Tint(o, "HideoutOuter", HideoutOuter);
            var post = LitColor("HideoutCornerPost", HideoutTrim, 0.2f);
            float wt = 0.3f * Inn;
            foreach (var c in new[] { new Vector2(0f, 0f), new Vector2(Cols * Module, 0f), new Vector2(0f, -Depth * Module), new Vector2(Cols * Module, -Depth * Module) })
                Prim(PrimitiveType.Cube, "CornerPost", annex, new Vector3(c.x, WallH * 0.5f, c.y), new Vector3(wt * 2.2f, WallH, wt * 2.2f), post);
            // 복도/방 사이 벽: 복도 쪽(_A, 문간 포함)과 방 쪽(_B / 문간을 반대로) 두 겹, 앞에서 두 번째 칸에 문
            for (int k = 0; k < Depth; k++)
            {
                var p = new Vector3(2f * Module, 0f, -(k + 0.5f) * Module);
                if (k == 1)
                {
                    Pack(W + "wall_modular_panelled_bakery_doorway", annex, p, -90f, Inn);
                    Pack(W + "wall_modular_panelled_bakery_doorway", annex, p, 90f, Inn);
                }
                else
                {
                    Pack(W + "wall_modular_panelled_bakery_straight_A", annex, p, -90f, Inn);
                    Pack(W + "wall_modular_panelled_bakery_straight_B", annex, p, -90f, Inn);
                }
            }
            // 지붕: 얇은 판 + 처마, 물탱크
            var roofMat = LitColor("HideoutRoof", new Color(0.42f, 0.44f, 0.52f), 0.1f);
            Prim(PrimitiveType.Cube, "HideoutRoof", annex, new Vector3(Cols * Module * 0.5f, WallH + 0.08f, -Depth * Module * 0.5f + 0.1f), new Vector3(Cols * Module + 0.4f, 0.16f, Depth * Module + 0.6f), roofMat);
            Prim(PrimitiveType.Cube, "HideoutEave", annex, new Vector3(Cols * Module * 0.5f, WallH - 0.02f, 0.18f), new Vector3(Cols * Module + 0.5f, 0.12f, 0.36f), post);
            Pack("KayKit_CityBuilderBits/Models/watertower", annex, new Vector3(Cols * Module * 0.7f, WallH + 0.16f, -Depth * Module * 0.6f), 0f, City);

            // 창 위치
            float winY = (0.37f + 3.62f) * 0.5f * Inn;
            float smallY = (0.97f + 3.22f) * 0.5f * Inn;
            h.roomWindow = h.L(5.5f * Module, winY, 0f);
            h.corridorWindow = h.L(0.5f * Module, smallY, 0f);
            // 복도 창은 열어 둔다 (카메라가 이 창으로 들어간다): 유리를 거의 투명하게
            if (corridorWindow != null)
                foreach (var r in corridorWindow.GetComponentsInChildren<Renderer>())
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == "Glass") ms[i] = Transparent("GlassOpen", new Color(0.8f, 0.9f, 1f, 0.03f), true, 0.2f);
                    r.sharedMaterials = ms;
                }

            // 커튼 (방 창 안쪽) — 책이 펼쳐질 때 바람에 부푼다
            foreach (int col in new[] { 3, 5 })
                h.curtains.Add(Pack(W + "curtains", annex, new Vector3((col + 0.5f) * Module, 3.45f * Inn, -0.45f), 180f, Inn).transform);

            // 방 불빛 (별이 들어오면 켜진다)
            var lights = new GameObject("RoomLights").transform; lights.SetParent(annex, false);
            AddRoomLight(h, PointLight("RoomCeiling", lights, new Vector3(5.8f, WallH - 0.45f, -2.8f), Warm, 7.5f, 1.8f, true));
            AddRoomLight(h, PointLight("RoomWindowLight", lights, new Vector3(7.6f, 1.6f, -0.9f), new Color(1f, 0.78f, 0.5f), 4f, 1.6f));
            AddRoomLight(h, PointLight("DeskLamp", lights, new Vector3(8.05f, 1.15f, -0.75f), new Color(1f, 0.74f, 0.45f), 3f, 1.4f, true));
            AddRoomLight(h, PointLight("FloorLamp", lights, new Vector3(8.05f, 1.75f, -4.7f), new Color(1f, 0.72f, 0.45f), 4.5f, 1.6f));
            AddRoomLight(h, PointLight("DoorSpill", lights, new Vector3(3.5f, 1.0f, -2.16f), new Color(1f, 0.76f, 0.48f), 3.2f, 1.2f));
            h.roomGlow = Transparent("RoomWindowGlow", new Color(1f, 0.72f, 0.42f, 0f), false);
            foreach (int col in new[] { 3, 5 })
            {
                var q = Prim(PrimitiveType.Quad, "RoomWindowGlow", annex, new Vector3((col + 0.5f) * Module, winY, 0.06f), new Vector3(1.25f * Inn * 1.6f, 2.6f * Inn, 1f), h.roomGlow, new Vector3(0f, 180f, 0f));
                q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // 복도는 처음부터 은은하게
            PointLight("CorridorLight", annex, new Vector3(1.44f, WallH - 0.4f, -2.4f), new Color(1f, 0.8f, 0.58f), 5f, 1.1f, true);
            PointLight("CorridorLightBack", annex, new Vector3(1.44f, WallH - 0.4f, -4.6f), new Color(1f, 0.8f, 0.58f), 3.5f, 0.6f);

            BuildCorridor(h);
            BuildDoor(h);
            BuildRoom(h);

            // 옥상 소품: 화분 몇 개
            string Pl = "TinyTreats_HousePlants/Models/";
            Pack(Pl + "yucca_plant_medium_potted", annex, new Vector3(-0.5f, 0f, -0.8f), 20f, Inn);
            Pack(Pl + "sansevieria_plant_small_potted", annex, new Vector3(-0.7f, 0f, -2.2f), 0f, Inn);
            Debug.Log("[Intro] 옥상 높이 " + roofY.ToString("F2") + ", 아지트 건물 " + hb.size.ToString("F2"));
            return h;
        }

        /// <summary>복도: 창 안쪽 왼쪽 벽에 작은 수납장 + 덩굴 화분(엘마가 쓰다듬는다), 러그, 액자, 끝에 수납장</summary>
        static void BuildCorridor(Hideout h)
        {
            var a = h.annex;
            string F = "KayKit_FurnitureBits/Models/";
            Pack(F + "cabinet_small", a, new Vector3(0.6f, 0f, -1.1f), 90f, Inn);   // 창 쪽으로: 문을 정면으로 볼 때 화면에 안 걸리게
            // 화분: 줄기가 늘어지지 않는 몬스테라(화분 바닥이 원점). 수납장 윗면(0.72m)에 바로 앉힌다
            h.plant = Pack("TinyTreats_HousePlants/Models/monstera_plant_medium_potted", a, new Vector3(0.58f, 0.72f, -1.1f), 35f, Inn * 0.44f).transform;   // 잎이 풍성한 중간 크기를 작게 (높이 약 0.65m)
            Pack(F + "rug_rectangle_stripes_A", a, new Vector3(1.44f, 0.012f, -3.3f), 90f, Inn * 0.85f);
            var frame = Pack(F + "pictureframe_medium", a, new Vector3(0.22f, 1.75f, -3.1f), 90f, Inn);
            Pack(F + "pictureframe_small_A", a, new Vector3(0.22f, 1.55f, -4.2f), 90f, Inn);
            Pack(F + "cabinet_medium_decorated", a, new Vector3(1.44f, 0f, -5.2f), 0f, Inn);
            Pack("TinyTreats_HousePlants/Models/sansevieria_plant_small_potted", a, new Vector3(2.2f, 0f, -0.6f), 0f, Inn);
            // 손 (화분을 쓰다듬는 엘마의 손 — 연출에서 움직인다). 오른손 하나만, 피부색
            var hand = new GameObject("ElmaHand").transform; hand.SetParent(a, false);
            var fit = Fit("PolyPizza/hands_lowpoly.glb", hand, Vector3.zero, 0f, 0.21f, false, go =>
            {
                Transform keep = null; float best = -999f;
                foreach (Transform c in go.transform)
                {
                    var rs = c.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    if (b.center.x > best) { best = b.center.x; keep = c; }
                }
                foreach (Transform c in go.transform) if (c != keep) c.gameObject.SetActive(false);
            });
            fit.localRotation = Quaternion.Euler(90f, 0f, 0f);   // 손가락이 앞(+z), 손바닥이 아래
            var skin = LitColor("ElmaSkin", new Color(0.96f, 0.78f, 0.66f), 0.25f);
            foreach (var r in fit.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = skin; r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.Off; }
            // 팔·몸은 만들지 않는다: 연출에서 손목이 늘 화면 아래 가장자리 밖에 있게 해서 손만 보이게 한다
            hand.gameObject.SetActive(false);
            h.hand = hand;
        }

        /// <summary>방문: 복도 쪽에서 보이는 문, DaCapo 명패, 문 아래 틈으로 새는 빛, 클릭 판정</summary>
        static void BuildDoor(Hideout h)
        {
            var a = h.annex;
            string W = "TinyTreats_BakeryInterior/Models/";
            // 문 피벗 = 경첩(문짝 오른쪽 끝). 회전 -90이면 지역 +x가 -z 쪽으로... 문짝은 피벗에서 -z로 1.15m
            var hinge = new GameObject("DoorHinge").transform; hinge.SetParent(a, false);
            hinge.localPosition = new Vector3(2f * Module, 0f, -1.5f * Module + 0.8f * Inn);
            hinge.localRotation = Quaternion.Euler(0f, -90f, 0f);
            var door = Pack(W + "door_modular", hinge, Vector3.zero, 0f, Inn);
            door.transform.localRotation = Quaternion.identity;
            var col = hinge.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(-0.8f * Inn, 1.4f * Inn, 0f); col.size = new Vector3(1.6f * Inn, 2.8f * Inn, 0.4f);
            h.door = hinge; h.doorCollider = col;
            // 문 아래 틈 빛 (복도 쪽)
            h.doorGap = Unlit("DoorGapGlow", new Color(1f, 0.75f, 0.45f) * 2f);
            // 문짝 복도 쪽 면 바로 아래에 붙인다 (떨어져 있으면 바닥에 하얀 막대가 놓인 것처럼 보인다)
            // (모델 바운즈는 손잡이까지 포함하므로 쓰지 않고, 문짝 판 앞면 = 경첩 면에서 약 5cm 앞에 둔다)
            Prim(PrimitiveType.Cube, "DoorGap", a, new Vector3(2f * Module - 0.06f, 0.006f, -1.5f * Module), new Vector3(0.012f, 0.012f, 1.6f * Inn * 0.8f), h.doorGap);
            h.doorLight = PointLight("DoorGapLight", a, new Vector3(2f * Module - 0.4f, 0.12f, -1.5f * Module), new Color(1f, 0.74f, 0.45f), 1.6f, 0f);
            // 명패 (문 위, 복도 쪽)
            var plateMat = LitColor("NamePlate", new Color(0.33f, 0.2f, 0.12f), 0.35f);
            var plate = Prim(PrimitiveType.Cube, "NamePlate", a, new Vector3(2f * Module - 0.25f, 2.36f, -1.5f * Module), new Vector3(0.04f, 0.3f, 0.95f), plateMat);
            var canvasGo = new GameObject("NameSign", typeof(Canvas));
            canvasGo.transform.SetParent(a, false);
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var crt = (RectTransform)canvasGo.transform;
            crt.sizeDelta = new Vector2(400f, 110f); crt.localScale = Vector3.one * 0.0021f;
            crt.localPosition = new Vector3(2f * Module - 0.28f, 2.36f, -1.5f * Module);
            crt.localRotation = Quaternion.Euler(0f, 90f, 0f);   // 복도(-x 쪽)에서 읽히게
            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(canvasGo.transform, false);
            var trt = (RectTransform)textGo.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            var text = textGo.GetComponent<Text>();
            text.text = "DaCapo"; text.fontSize = 80; text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(1f, 0.86f, 0.58f);
            text.horizontalOverflow = HorizontalWrapMode.Overflow; text.verticalOverflow = VerticalWrapMode.Overflow;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            h.nameSign = canvasGo.transform;
            PointLight("NamePlateLamp", a, new Vector3(2f * Module - 0.6f, 2.65f, -1.5f * Module), new Color(1f, 0.78f, 0.5f), 1.8f, 0.9f);
        }

        /// <summary>방: 악기와 책상 등이 조금 어지럽지만 따뜻하게. 책상 위 책 하나가 은은히 빛난다 (지침서 5.5)</summary>
        static void BuildRoom(Hideout h)
        {
            var a = h.annex;
            string F = "KayKit_FurnitureBits/Models/";
            string Pl = "TinyTreats_HousePlants/Models/";
            string PP = "PolyPizza/";
            // 바닥 러그
            Pack(F + "rug_rectangle_A", a, new Vector3(5.6f, 0.012f, -3.2f), 8f, Inn * 1.25f);
            Pack(F + "rug_oval_B", a, new Vector3(7.4f, 0.024f, -1.7f), -10f, Inn * 0.8f);
            // 뒷벽 왼쪽: 피아노 + 의자 + 악보
            Fit(PP + "piano_upright.glb", a, new Vector3(4.1f, 0f, -5.0f), 180f, 1.25f, true);
            Pack(F + "chair_stool_wood", a, new Vector3(4.15f, 0f, -4.1f), 12f, Inn);
            // 뒷벽 오른쪽: 수납장 + 선반 두 단 + 책
            Pack(F + "cabinet_medium_decorated", a, new Vector3(6.9f, 0f, -5.2f), 0f, Inn);
            Pack(F + "shelf_B_large_decorated", a, new Vector3(6.9f, 1.75f, -5.54f), 0f, Inn);
            Pack(F + "shelf_A_big", a, new Vector3(5.6f, 2.1f, -5.54f), 0f, Inn * 0.8f);
            Pack(F + "book_set", a, new Vector3(5.4f, 2.18f + 0.18f, -5.36f), 0f, Inn * 0.8f);
            Pack(Pl + "monstera_plant_medium_potted", a, new Vector3(8.0f, 0f, -5.05f), 40f, Inn * 0.9f);
            // 가운데 러그 위 드럼, 옆에 앰프 + 헤드폰
            Fit(PP + "drumkit.glb", a, new Vector3(5.5f, 0f, -3.7f), 160f, 0.98f, true);
            Fit(PP + "guitar_amp.glb", a, new Vector3(6.9f, 0f, -4.15f), -30f, 0.5f, true);
            Fit(PP + "headphones.glb", a, new Vector3(6.9f, 0.5f, -4.15f), 20f, 0.2f, true, null, new Vector3(-80f, 0f, 0f), true);
            // 오른쪽 벽: 소파 + 쿠션, 스탠드 조명, 기타
            Pack(F + "couch_pillows", a, new Vector3(7.85f, 0f, -3.1f), -90f, Inn);
            Pack(F + "lamp_standing", a, new Vector3(8.05f, 0f, -4.6f), 0f, Inn);
            Fit(PP + "guitar_acoustic_stand.glb", a, new Vector3(8.05f, 0f, -1.85f), -60f, 1.0f, true);
            Pack(F + "pictureframe_large_A", a, new Vector3(8.42f, 1.75f, -3.1f), -90f, Inn);
            // 앞벽: 별이 들어온 창 아래 책상 + 의자 + 탁상 조명 + 머그 + 빛나는 책
            Pack(F + "table_medium", a, new Vector3(7.6f, 0f, -1.0f), 0f, Inn);
            Pack(F + "chair_A_wood", a, new Vector3(6.75f, 0f, -1.05f), 95f, Inn);   // 책상 왼쪽으로 빼 둔 의자 (책상 쪽 시야를 가리지 않게)
            Pack(F + "lamp_table", a, new Vector3(8.2f, 0.72f, -0.5f), 0f, Inn * 0.55f);
            Pack("TinyTreats_BakeryInterior/Models/mug_A_yellow", a, new Vector3(7.95f, 0.72f, -1.35f), 40f, Inn * 0.45f);
            // 두 창 사이: 보면대 + 스툴 위 바이올린, 트럼펫
            Pack(F + "chair_stool_wood", a, new Vector3(5.3f, 0f, -1.25f), 0f, Inn);
            Fit(PP + "violin.glb", a, new Vector3(5.3f, 0.36f, -1.25f), 30f, 0.6f, true, null, new Vector3(0f, 0f, 88f), true);   // 눕힌 뒤라 가장 긴 변(몸통 길이) 기준
            // 문 옆 구석: 작은 수납장 위 축음기, 화분
            Pack(F + "cabinet_small", a, new Vector3(3.55f, 0f, -0.65f), 0f, Inn);
            Fit(PP + "gramophone.glb", a, new Vector3(3.55f, 0.72f, -0.65f), 150f, 0.55f, true);
            Pack(Pl + "yucca_plant_medium_potted", a, new Vector3(3.5f, 0f, -4.7f), 0f, Inn * 0.9f);
            Fit(PP + "saxophone.glb", a, new Vector3(4.9f, 0f, -4.6f), 220f, 0.65f, true);
            Fit(PP + "trumpet.glb", a, new Vector3(7.2f, 0.73f, -0.65f), 70f, 0.4f, true, null, null, true);
            // 바닥과 피아노 위 악보 (조금 어지럽게)
            var paper = LitColor("SheetPaper", new Color(0.93f, 0.9f, 0.8f), 0.05f);
            var rr = new System.Random(3);
            for (int i = 0; i < 11; i++)
            {
                float x = 4.3f + (float)rr.NextDouble() * 3.3f, z = -1.6f - (float)rr.NextDouble() * 3.4f;
                Prim(PrimitiveType.Cube, "Sheet", a, new Vector3(x, 0.012f + i * 0.0006f, z), new Vector3(0.21f, 0.002f, 0.29f), paper, new Vector3(0f, (float)rr.NextDouble() * 180f, 0f));
            }
            Prim(PrimitiveType.Cube, "SheetOnPiano", a, new Vector3(4.1f, 1.26f, -5.0f), new Vector3(0.3f, 0.002f, 0.22f), paper, new Vector3(0f, 8f, 0f));
            // 줄전구 (천장 아래로 늘어진)
            BuildStringLights(h, new Vector3(3.3f, 2.68f, -0.55f), new Vector3(8.2f, 2.68f, -5.2f), 16);
            // 책: 처음부터 펼쳐진 채 책상 위에 놓여 있다. 빛은 은은하게만 (연출에서 카메라가 이 책장 속으로 들어간다)
            var open = Fit(PP + "book_open.glb", a, new Vector3(7.35f, 0.725f, -0.95f), 200f, 0.36f, true, null, null, true);
            h.bookOpen = open;
            h.bookLight = PointLight("BookLight", a, new Vector3(7.35f, 1.35f, -0.95f), new Color(1f, 0.82f, 0.55f), 1.5f, 0.18f);   // 책장 위 멀찍이·약하게 (가까우면 흰 책장이 하얗게 탄다)
            h.bookDust = BookDust(a, new Vector3(7.35f, 0.9f, -0.95f));
        }

        static void BuildStringLights(Hideout h, Vector3 from, Vector3 to, int bulbs)
        {
            var a = h.annex;
            var lr = new GameObject("StringLights", typeof(LineRenderer)).GetComponent<LineRenderer>();
            lr.transform.SetParent(a, false); lr.useWorldSpace = false;
            int n = 24; lr.positionCount = n;
            for (int i = 0; i < n; i++) { float t = i / (n - 1f); lr.SetPosition(i, Vector3.Lerp(from, to, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.35f); }
            lr.widthMultiplier = 0.012f; lr.sharedMaterial = LitColor("Wire", new Color(0.05f, 0.04f, 0.04f), 0.2f);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            var bulb = Unlit("StringBulb", new Color(1f, 0.78f, 0.45f) * 3.5f);
            for (int i = 1; i < bulbs; i++)
            {
                float t = i / (float)bulbs;
                var p = Vector3.Lerp(from, to, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.35f + 0.04f);
                Prim(PrimitiveType.Sphere, "Bulb", a, p, Vector3.one * 0.05f, bulb).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (float t in new[] { 0.3f, 0.7f })
                AddRoomLight(h, PointLight("StringLight", a.Find("RoomLights") ?? a, Vector3.Lerp(from, to, t) + Vector3.down * 0.4f, new Color(1f, 0.75f, 0.45f), 3.5f, 0.8f));
        }

        static ParticleSystem BookDust(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("BookDust"); go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = true; main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f); main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.86f, 0.55f), new Color(0.85f, 0.75f, 1f));
            main.gravityModifier = -0.01f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 200;
            var em = ps.emission; em.rateOverTime = 3f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.18f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.08f; noise.frequency = 0.5f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/StarDust.mat");
            pr.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>재질 색을 곱해 물들인 사본으로 바꾼다 (같은 이름 사본은 공유)</summary>
        static void Tint(GameObject go, string name, Color c)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || ms[i].name.Contains("Glass")) continue;
                    string key = name + "_" + ms[i].name;
                    if (!mats.TryGetValue(key, out var m))
                    {
                        m = MatAsset(key, ms[i].shader);
                        m.CopyPropertiesFromMaterial(ms[i]);
                        m.SetColor("_BaseColor", c);
                        EditorUtility.SetDirty(m); mats[key] = m;
                    }
                    ms[i] = m;
                }
                r.sharedMaterials = ms;
            }
        }

        /// <summary>
        /// 크기 단위가 제각각인 모델(PolyPizza .glb)을 실제 크기로 맞춰 놓는다: 감싸는 빈 오브젝트를 만들고,
        /// 모델의 높이(또는 maxDim이면 가장 긴 변)가 size가 되도록 배율을 정한 뒤 바닥 가운데가 원점에 오게 옮긴다.
        /// </summary>
        static Transform Fit(string path, Transform parent, Vector3 localPos, float yaw, float size, bool keepMaterials, System.Action<GameObject> prep = null, Vector3? tilt = null, bool maxDim = false)
        {
            var wrap = new GameObject("Fit_" + System.IO.Path.GetFileNameWithoutExtension(path)).transform;
            wrap.SetParent(parent, false);
            wrap.localPosition = localPos; wrap.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Packs + "/" + path);
            if (prefab == null) { Debug.LogWarning("[Intro] 모델 없음: " + path); return wrap; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            prep?.Invoke(go);
            var inner = new GameObject("Model").transform; inner.SetParent(wrap, false);
            if (tilt.HasValue) inner.localRotation = Quaternion.Euler(tilt.Value);
            go.transform.SetParent(inner, false);
            go.transform.localPosition = Vector3.zero;
            // 감싼 공간에서 크기 재기 (회전·위치를 잠시 0으로)
            var saveP = wrap.position; var saveR = wrap.rotation; var saveS = wrap.localScale;
            wrap.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var b = BoundsOf(go);
            float cur = maxDim ? Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) : b.size.y;
            float k = cur > 1e-5f ? size / cur : 1f;
            go.transform.localScale *= k;
            b = BoundsOf(go);
            go.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            wrap.SetPositionAndRotation(saveP, saveR);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            if (!keepMaterials) Restyle(go, "PolyPizza");
            return wrap;
        }

        static void AddRoomLight(Hideout h, Light l) { h.roomLights.Add(l); h.roomLightIntensity.Add(l.intensity); }

        /// <summary>건물 옥상 바닥 높이: 위에서 아래로 광선을 쏴서 가운데 지붕 면을 찾는다 (난간 높이가 아니라 실제 바닥)</summary>
        static float RoofHeight(GameObject building, Bounds hb)
        {
            var added = new List<MeshCollider>();
            foreach (var mf in building.GetComponentsInChildren<MeshFilter>()) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc); }
            Physics.SyncTransforms();
            float y = hb.max.y;
            if (Physics.Raycast(new Vector3(hb.center.x, hb.max.y + 5f, hb.center.z), Vector3.down, out var hit, 50f)) y = hit.point.y;
            foreach (var mc in added) Object.DestroyImmediate(mc);
            return y;
        }

        // ------------------------------------------------------------------ 하늘 · 구름 · 별똥별 (예전 TitleSceneSetup에서 가져옴)

        static Material BuildNightSky(Camera cam)
        {
            var m = MatAsset("NightSky", Shader.Find("Dacapo/NightSky"));
            m.SetVector("_MoonDir", new Vector4(-0.5f, 0.44f, -0.75f, 0f));
            m.SetFloat("_Exposure", 0f);
            EditorUtility.SetDirty(m);
            RenderSettings.skybox = m;
            cam.clearFlags = CameraClearFlags.Skybox;
            return m;
        }

        static Texture2D MakeTex(string name, int w, int h, System.Func<float, float, Color> f, bool clamp = true, bool alpha = true)
        {
            string path = Gen + "/" + name + ".png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            tex.SetPixels(px); tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;      // 2D 프로젝트 기본값(Sprite)이 아니라 일반 텍스처로
            imp.alphaIsTransparency = alpha; imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; imp.mipmapEnabled = alpha;
            if (!alpha) imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>GLSL식 smoothstep (Mathf.SmoothStep은 두 값 사이 보간이라 경계 처리에 쓰면 안 된다)</summary>
        static float SStep(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

        static float Fbm(float x, float y) { return Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.1f + 5f, y * 2.1f) * 0.3f + Mathf.PerlinNoise(x * 4.3f, y * 4.3f + 9f) * 0.15f; }

        static Material GlowMat(string name, Texture tex, Color c)
        {
            var m = MatAsset(name, Shader.Find("Dacapo/Glow"));
            m.SetTexture("_MainTex", tex); m.SetColor("_Color", c);
            EditorUtility.SetDirty(m);
            return m;
        }

        static List<Transform> BuildClouds()
        {
            var tex = MakeTex("CloudPuff", 256, 128, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f, dy = (v - 0.42f) * 2.6f;
                float shape = Mathf.Clamp01(1f - (dx * dx + dy * dy));
                float n = Fbm(u * 5f, v * 3f);
                float a = SStep(0.25f, 0.65f, shape * (0.55f + n * 0.9f));
                float top = SStep(0.3f, 0.9f, v);
                return new Color(0.55f + 0.45f * top, 0.5f + 0.42f * top, 0.75f + 0.25f * top, a);
            });
            var mat = Transparent("Cloud", new Color(0.48f, 0.42f, 0.7f, 0.55f), false);
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_Cull", 0f);
            var list = new List<Transform>();
            var group = new GameObject("Clouds").transform; group.SetParent(root, false);
            var r = new System.Random(5);
            for (int i = 0; i < 14; i++)
            {
                float az = (float)(-0.9 + 1.8 * r.NextDouble()) + (i % 2 == 0 ? 0f : Mathf.PI);
                float dist = 180f + 120f * (float)r.NextDouble();
                var p = new Vector3(Mathf.Sin(az) * dist, 45f + 70f * (float)r.NextDouble(), -Mathf.Cos(az) * dist);
                var q = Prim(PrimitiveType.Quad, "Cloud", group, p, new Vector3(110f + 90f * (float)r.NextDouble(), 40f + 25f * (float)r.NextDouble(), 1f), mat);
                q.rotation = Quaternion.LookRotation(p - new Vector3(0f, 10f, 5f));
                q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                list.Add(q);
            }
            return list;
        }

        /// <summary>달: 안개에 묻히지 않도록 빛 효과 재질(더하기 혼합)의 판으로, 거리 쪽을 바라보게</summary>
        static void BuildMoon()
        {
            var tex = MakeTex("MoonDisc", 256, 256, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                float disc = 1f - SStep(0.38f, 0.42f, d);
                float spots = 1f - 0.18f * SStep(0.45f, 0.75f, Fbm(u * 6f, v * 6f));
                float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 3f) * 0.35f;
                float a = Mathf.Clamp01(disc * spots + halo);
                return new Color(1f, 0.95f, 0.84f, a);
            });
            var pos = new Vector3(-150f, 135f, -230f);
            var q = Prim(PrimitiveType.Quad, "Moon", root, pos, Vector3.one * 58f, GlowMat("MoonGlow", tex, new Color(1f, 0.96f, 0.88f, 1f) * 1.3f));
            q.rotation = Quaternion.LookRotation(pos - new Vector3(0f, 2f, 14f));
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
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
            string path = Gen + "/SkyStars.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("SkyStars", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
            return mat;
        }

        static Transform BuildShootingStar(out Light light, out TrailRenderer ribbon, out TrailRenderer core, out ParticleSystem dust, out Transform glow, out Transform sparkle)
        {
            var soft = MakeTex("SoftGlow", 128, 128, (u, v) => { float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f; float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f); return new Color(1f, 1f, 1f, a); });
            var star4 = MakeTex("Sparkle4", 128, 128, (u, v) =>
            {
                float x = Mathf.Abs(u - 0.5f) * 2f, y = Mathf.Abs(v - 0.5f) * 2f;
                float cross = Mathf.Max(Mathf.Clamp01(1f - x / 0.06f) * Mathf.Clamp01(1f - y), Mathf.Clamp01(1f - y / 0.06f) * Mathf.Clamp01(1f - x));
                float c = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) / 0.25f);
                return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Pow(cross, 1.6f) + c * c));
            });
            var ribbonTex = MakeTex("RibbonFade", 64, 64, (u, v) => { float e = 1f - Mathf.Abs(v - 0.5f) * 2f; return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(e), 1.6f)); });

            var star = new GameObject("ShootingStar").transform; star.SetParent(root, false);
            Prim(PrimitiveType.Sphere, "Core", star, Vector3.zero, Vector3.one * 0.5f, Unlit("StarHot", new Color(1f, 0.96f, 0.88f) * 24f)).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            glow = Prim(PrimitiveType.Quad, "Glow", star, Vector3.zero, Vector3.one * 7f, GlowMat("StarGlow", soft, new Color(1f, 0.82f, 0.55f, 1f) * 1.6f));
            sparkle = Prim(PrimitiveType.Quad, "Sparkle", star, Vector3.zero, Vector3.one * 5f, GlowMat("StarSparkle", star4, new Color(1f, 0.95f, 0.85f, 1f) * 2.2f));
            foreach (var q in new[] { glow, sparkle }) q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            ribbon = star.gameObject.AddComponent<TrailRenderer>();
            ribbon.time = 2.6f; ribbon.minVertexDistance = 0.25f; ribbon.textureMode = LineTextureMode.Stretch;
            ribbon.widthCurve = new AnimationCurve(new Keyframe(0f, 1.4f), new Keyframe(0.25f, 1.0f), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.79f), 0f), new GradientColorKey(new Color(1f, 0.74f, 0.47f), 0.25f), new GradientColorKey(new Color(0.78f, 0.68f, 1f), 0.7f), new GradientColorKey(new Color(0.5f, 0.44f, 0.92f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.3f), new GradientAlphaKey(0.25f, 0.75f), new GradientAlphaKey(0f, 1f) });
            ribbon.colorGradient = g;
            ribbon.sharedMaterial = GlowMat("StarRibbon", ribbonTex, Color.white * 1.4f);
            ribbon.shadowCastingMode = ShadowCastingMode.Off; ribbon.emitting = false;

            var coreGo = new GameObject("CoreTrail"); coreGo.transform.SetParent(star, false);
            core = coreGo.AddComponent<TrailRenderer>();
            core.time = 0.7f; core.minVertexDistance = 0.15f; core.textureMode = LineTextureMode.Stretch;
            core.widthCurve = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(1f, 0f));
            var g2 = new Gradient();
            g2.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.85f, 0.6f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            core.colorGradient = g2;
            core.sharedMaterial = GlowMat("StarCore", ribbonTex, Color.white * 3f);
            core.shadowCastingMode = ShadowCastingMode.Off; core.emitting = false;

            var dustGo = new GameObject("GoldDust"); dustGo.transform.SetParent(star, false);
            dust = dustGo.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.duration = 10f; main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.38f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.86f, 0.55f), new Color(0.82f, 0.72f, 1f));
            main.gravityModifier = 0.015f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var em = dust.emission; em.rateOverTime = 0f; em.rateOverDistance = 10f; em.enabled = false;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.3f;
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
            light.type = LightType.Point; light.color = new Color(1f, 0.84f, 0.62f); light.range = 30f; light.intensity = 0f;
            light.shadows = LightShadows.Soft; light.shadowStrength = 0.85f;
            light.transform.SetParent(star, false);
            return star;
        }
    }
}
