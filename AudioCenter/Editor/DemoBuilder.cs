using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AudioCenter.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace AudioCenter.Editing
{
    /// <summary>Builds the example sounds and the demo scenes in the user's project. Existing example assets are kept.</summary>
    internal static class DemoBuilder
    {
        const string Root = RoomAssets.Root + "/Examples";

        [MenuItem("Tools/Audio Center/Make 2D Demo", priority = 20)]
        static void Make2D() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(false); }
        [MenuItem("Tools/Audio Center/Make 3D Demo", priority = 21)]
        static void Make3D() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(true); }

        public static void Build(bool is3D)
        {
            try
            {
                EditorUtility.DisplayProgressBar("Audio Center", "Making the example sounds and music", 0.3f);
                // First, because opening a scene unloads assets that nothing in it uses yet.
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                SetupWizard.CreateMixer(true, true, true, true);
                var kit = Content(is3D);
                EditorUtility.DisplayProgressBar("Audio Center", "Building the scene", 0.8f);
                if (is3D) Scene3D(kit); else Scene2D(kit);
                EditorSceneManager.SaveScene(scene, $"{Root}/Demo {(is3D ? "3D" : "2D")}.unity");
                AssetDatabase.SaveAssets();
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        // ---------- Content ----------

        sealed class Kit
        {
            public bool is3D;
            public SoundEvent grass, stone, wood, hit, explosion, coin, fire, wind, birds, drips, click, hover, stinger;
            public List<SoundEvent> lines;
            public MusicTrack calm, battle;
            public SurfaceSet surfaces;
            public MixState cave, muffled;
        }

        static T Asset<T>(string folder, string name, Action<T> setup) where T : ScriptableObject
        {
            var found = AssetDatabase.LoadAssetAtPath<T>($"{Root}/{folder}/{name}.asset");
            return found != null ? found : RoomAssets.Create(Root + "/" + folder, name, setup);
        }

        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{name}.wav");

        static void WriteAudio()
        {
            RoomAssets.EnsureFolder(Root + "/Audio");
            var written = new List<string>();
            if (Clip("battle_140bpm_intro") != null) return;
            foreach (var pair in ExampleSynth.All())
            {
                string path = $"{Root}/Audio/{pair.Key}.wav";
                if (File.Exists(path)) continue;
                ExampleSynth.WriteWav(path, pair.Value);
                written.Add(path);
            }
            AssetDatabase.Refresh();
            // Music and long loops stay compressed in memory, as the project check advises.
            foreach (string path in written.Where(p => p.Contains("bpm") || p.Contains("_loop")))
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                var s = importer.defaultSampleSettings;
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }
        }

        static Kit Content(bool is3D)
        {
            WriteAudio();
            var world = is3D ? SpaceMode.World3D : SpaceMode.World2D;
            string folder = is3D ? "Sounds 3D" : "Sounds 2D";
            AudioBus effects = RoomAssets.GuessBus("Effects"), ambience = RoomAssets.GuessBus("Ambience"),
                voice = RoomAssets.GuessBus("Dialogue"), ui = RoomAssets.GuessBus("UI"), music = RoomAssets.GuessBus("Music");

            SoundEvent Event(string where, string name, string clip, int count, AudioBus bus, SpaceMode space, Action<SoundEvent> more = null) =>
                Asset<SoundEvent>(where, name, s =>
                {
                    if (count == 0) s.clips.Add(new ClipEntry { clip = Clip(clip) });
                    for (int i = 1; i <= count; i++) s.clips.Add(new ClipEntry { clip = Clip($"{clip}_{i:00}") });
                    s.bus = bus;
                    s.space = space;
                    s.maxDistance = 25f;
                    more?.Invoke(s);
                });
            void Exact(SoundEvent s) { s.volumeDb = s.pitch = Vector2.zero; }
            void Loop(SoundEvent s) { Exact(s); s.loop = true; s.fadeIn = s.fadeOut = 0.6f; }

            var kit = new Kit
            {
                is3D = is3D,
                grass = Event(folder, "Footstep Grass", "step_grass", 4, effects, world),
                stone = Event(folder, "Footstep Stone", "step_stone", 4, effects, world),
                wood = Event(folder, "Footstep Wood", "step_wood", 4, effects, world),
                hit = Event(folder, "Crate Hit", "hit", 3, effects, world, s => { s.maxInstances = 4; s.cooldown = 0.06f; }),
                explosion = Event(folder, "Explosion", "explosion", 3, effects, world, s =>
                    { s.maxInstances = 5; s.priority = SoundPriority.High; s.maxDistance = 40f; s.minDistance = 4f; s.pitch = new Vector2(-2f, 1f); }),
                coin = Event(folder, "Coin", "coin", 0, effects, world, s => s.pitch = Vector2.zero),
                fire = Event(folder, "Fire", "fire_loop", 0, ambience, world, s => { Loop(s); s.minDistance = 1.5f; s.maxDistance = 14f; s.occlusion = true; }),
                birds = Event(folder, "Birds", "bird", 3, ambience, world, s => { s.volumeDb = new Vector2(-9f, -4f); s.pitch = new Vector2(-2f, 2f); s.minDistance = 4f; }),
                drips = Event(folder, "Cave Drips", "drip", 3, ambience, world, s => { s.pitch = new Vector2(-3f, 3f); s.volumeDb = new Vector2(-8f, -2f); }),
                wind = Event("Sounds", "Wind", "wind_loop", 0, ambience, SpaceMode.Flat, s => { Loop(s); s.volumeDb = new Vector2(-8f, -8f); }),
                click = Event("Sounds", "UI Click", "ui_click", 0, ui, SpaceMode.Flat, Exact),
                hover = Event("Sounds", "UI Hover", "ui_hover", 0, ui, SpaceMode.Flat, Exact),
                stinger = Event("Sounds", "Stinger", "stinger", 0, music, SpaceMode.Flat, Exact)
            };
            SoundEvent Line(string name, string clip, string text) => Event("Sounds", name, clip, 0, voice, SpaceMode.Flat, s =>
                { Exact(s); s.caption = text; s.maxInstances = 1; s.priority = SoundPriority.Critical; });
            kit.lines = new List<SoundEvent>
            {
                Line("Line Fire", "voice_fire", "Walk behind the wall, and the fire sounds muffled."),
                Line("Line Cave", "voice_cave", "The music drops inside the cave."),
                Line("Line Fight", "voice_fight", "Step on the red ground, and the drums join in.")
            };

            AnimationCurve Rise(float from, float to) => new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(from, 0f), new Keyframe(to, 1f), new Keyframe(1f, 1f));
            void Layer(MusicTrack t, string name, AnimationCurve curve) =>
                t.layers.Add(new MusicLayer { name = name, clip = Clip($"{t.name.ToLowerInvariant()}_{t.bpm:0}bpm_{name.ToLowerInvariant()}"), intensity = curve });
            var always = AnimationCurve.Constant(0f, 1f, 1f);
            kit.calm = Asset<MusicTrack>("Music", "Calm", t =>
            {
                t.bpm = 100f;
                t.bus = music;
                Layer(t, "Pads", always);
                Layer(t, "Pulse", Rise(0.1f, 0.35f));
                Layer(t, "Drums", Rise(0.4f, 0.65f));
                Layer(t, "Lead", Rise(0.7f, 0.95f));
            });
            kit.battle = Asset<MusicTrack>("Music", "Battle", t =>
            {
                t.bpm = 140f;
                t.bus = music;
                t.intro = Clip("battle_140bpm_intro");
                t.crossfade = 0.15f;
                Layer(t, "Drive", always);
                Layer(t, "Stabs", Rise(0.1f, 0.5f));
                Layer(t, "Lead", Rise(0.5f, 0.9f));
            });

            MixState.BusChange Down(AudioBus bus, float db) => new MixState.BusChange { bus = bus, changeDb = db };
            kit.cave = Asset<MixState>("Mix States", "Cave", m => { m.changes.Add(Down(music, -10f)); m.fadeIn = m.fadeOut = 0.8f; });
            kit.muffled = Asset<MixState>("Mix States", "Muffled", m =>
                { m.changes.Add(Down(music, -14f)); m.changes.Add(Down(effects, -10f)); m.changes.Add(Down(ambience, -10f)); });

            PhysicsMaterial Surface3D(string name) => Physical(name, ".physicMaterial", () => new PhysicsMaterial(name));
            PhysicsMaterial2D Surface2D(string name) => Physical(name, ".physicsMaterial2D", () => new PhysicsMaterial2D(name));
            kit.surfaces = Asset<SurfaceSet>("Surfaces", is3D ? "Ground 3D" : "Ground 2D", s =>
            {
                s.fallback = kit.grass;
                foreach (var (name, sound) in new[] { ("Stone", kit.stone), ("Wood", kit.wood) })
                {
                    var surface = new SurfaceSet.Surface { name = name, sound = sound };
                    if (is3D) surface.materials.Add(Surface3D(name)); else surface.materials2D.Add(Surface2D(name));
                    s.surfaces.Add(surface);
                }
            });
            return kit;
        }

        static T Physical<T>(string name, string extension, Func<T> make) where T : UnityEngine.Object
        {
            string path = $"{Root}/Surfaces/{name}{extension}";
            var found = AssetDatabase.LoadAssetAtPath<T>(path);
            if (found != null) return found;
            RoomAssets.EnsureFolder(Root + "/Surfaces");
            var made = make();
            AssetDatabase.CreateAsset(made, path);
            return made;
        }

        // ---------- Shared scene parts ----------

        static void Set(Component target, params (string field, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var p = so.FindProperty(field) ?? throw new ArgumentException($"{target.GetType().Name} has no field {field}");
                if (value is IEnumerable<UnityEngine.Object> list && !(value is UnityEngine.Object))
                {
                    var items = list.ToArray();
                    p.arraySize = items.Length;
                    for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                }
                else if (value is float f) p.floatValue = f;
                else if (value is bool b) p.boolValue = b;
                else if (value is Vector3 v3) p.vector3Value = v3;
                else if (value is Vector2 v2) p.vector2Value = v2;
                else if (value is Enum e) p.enumValueIndex = Convert.ToInt32(e);
                else p.objectReferenceValue = (UnityEngine.Object)value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Place(string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            return go.transform;
        }

        static void SharedParts(Kit kit, DemoPlayer player, Camera camera, List<Transform> places)
        {
            // On the player, but not turning with it, so left on screen is left in the headphones.
            var ears = new GameObject("Ears", typeof(AudioListener), typeof(AudioCenterListener), typeof(DemoEars));
            ears.transform.position = player.transform.position;
            Set(ears.GetComponent<DemoEars>(), ("follow", player.transform));

            Place("Wind", Vector3.zero).gameObject.AddComponent<SoundEmitter>().Sound = kit.wind;
            var birds = Place("Birds", Vector3.zero).gameObject.AddComponent<RandomAmbience>();
            birds.Sounds.Add(kit.birds);
            Set(birds, ("interval", new Vector2(2f, 6f)), ("distance", new Vector2(6f, 16f)), ("flatWorld", !kit.is3D));

            string theme = Root + "/UI/Demo Theme.tss", panel = Root + "/UI/Demo Panel.asset";
            RoomAssets.EnsureFolder(Root + "/UI");
            if (!File.Exists(theme))
            {
                File.WriteAllText(theme, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(theme);
            }
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(panel);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(theme);
                settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                settings.referenceResolution = new Vector2Int(1280, 720);
                settings.match = 1f;
                AssetDatabase.CreateAsset(settings, panel);
            }
            var ui = new GameObject("Demo Panel", typeof(UIDocument));
            ui.GetComponent<UIDocument>().panelSettings = settings;
            var mixer = RoomAssets.Settings.buses.Where(b => b != null && b.parent != null);
            Set(ui.AddComponent<DemoPanel>(), ("player", player), ("view", camera), ("calm", kit.calm), ("battle", kit.battle),
                ("stinger", kit.stinger), ("explosion", kit.explosion), ("hover", kit.hover), ("click", kit.click), ("lines", kit.lines),
                ("buses", mixer), ("muffled", kit.muffled), ("places", places));
        }

        // ---------- 3D ----------

        static Material Paint(string name, Color color, GameObject source)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var found = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (found != null) return found;
            RoomAssets.EnsureFolder(Root + "/Materials");
            // Copied from the primitive, so it suits whichever render pipeline the project uses.
            var made = new Material(source.GetComponent<Renderer>().sharedMaterial) { name = name, color = color };
            AssetDatabase.CreateAsset(made, path);
            return made;
        }

        static GameObject Shape(PrimitiveType type, string name, Vector3 at, Vector3 size, string paint, Color color, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.position = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Paint(paint, color, go);
            if (!solid) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static readonly Color Grass = new Color(0.36f, 0.52f, 0.3f), Stone = new Color(0.55f, 0.56f, 0.58f), Wood = new Color(0.58f, 0.41f, 0.27f),
            Rock = new Color(0.33f, 0.33f, 0.38f), Red = new Color(0.66f, 0.24f, 0.2f), Flame = new Color(1f, 0.56f, 0.16f),
            Gold = new Color(1f, 0.8f, 0.25f), Leaf = new Color(0.24f, 0.41f, 0.25f), Hero = new Color(0.93f, 0.9f, 0.82f), Crate = new Color(0.72f, 0.53f, 0.33f);

        static void Scene3D(Kit kit)
        {
            var camera = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(0f, 11f, -9f), Quaternion.Euler(50f, 0f, 0f));
            camera.fieldOfView = 50f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.56f, 0.69f, 0.74f);
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.2f;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            Shape(PrimitiveType.Cube, "Grass", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), "Grass", Grass);
            // Each patch sits a little lower than a step, so nothing trips the player.
            var stone = Shape(PrimitiveType.Cube, "Stone Path", new Vector3(0f, -0.48f, 0f), new Vector3(5f, 1f, 16f), "Stone", Stone);
            stone.GetComponent<Collider>().sharedMaterial = kit.surfaces.surfaces[0].materials[0];
            var wood = Shape(PrimitiveType.Cube, "Wood Deck", new Vector3(8f, -0.47f, 4f), new Vector3(7f, 1f, 7f), "Wood", Wood);
            wood.GetComponent<Collider>().sharedMaterial = kit.surfaces.surfaces[1].materials[0];

            var places = new List<Transform>();

            // Fire, with a wall to hide behind.
            var fire = Place("Fire", new Vector3(-8f, 0.3f, 5f));
            fire.gameObject.AddComponent<SoundEmitter>().Sound = kit.fire;
            for (int i = 0; i < 3; i++)
            {
                var log = Shape(PrimitiveType.Cylinder, "Log", fire.position, new Vector3(0.22f, 0.7f, 0.22f), "Wood", Wood, false);
                log.transform.rotation = Quaternion.Euler(80f, i * 60f, 0f);
                log.transform.SetParent(fire, true);
            }
            Shape(PrimitiveType.Sphere, "Flame", fire.position + Vector3.up * 0.45f, new Vector3(0.6f, 1.1f, 0.6f), "Flame", Flame, false).transform.SetParent(fire, true);
            var glow = new GameObject("Glow", typeof(Light)).GetComponent<Light>();
            glow.transform.SetParent(fire, false);
            glow.transform.localPosition = Vector3.up * 1.2f;
            glow.color = Flame;
            glow.range = 7f;
            glow.intensity = 3f;
            Shape(PrimitiveType.Cube, "Wall", new Vector3(-8f, 1.1f, 8f), new Vector3(6f, 2.2f, 0.5f), "Rock", Rock);
            places.Add(Place("Fire, muffled behind the wall", new Vector3(-8f, 2.3f, 5f)));

            // Cave: three walls, drips, a quieter mix and Unity's own reverb.
            var cave = Place("Cave", new Vector3(-7f, 0f, -7f));
            foreach (var (at, size) in new[] { (new Vector3(-3f, 1.3f, 0f), new Vector3(0.8f, 2.6f, 6.8f)), (new Vector3(0f, 1.3f, 3f), new Vector3(6f, 2.6f, 0.8f)), (new Vector3(0f, 0.5f, -3f), new Vector3(6f, 1f, 0.8f)) })
                Shape(PrimitiveType.Cube, "Rock", cave.position + at, size, "Rock", Rock).transform.SetParent(cave, true);
            var caveBox = cave.gameObject.AddComponent<BoxCollider>();
            caveBox.isTrigger = true;
            caveBox.center = new Vector3(0.2f, 1.5f, 0f);
            caveBox.size = new Vector3(6f, 3f, 5.4f);
            cave.gameObject.AddComponent<AudioZone>().Configure("Player", null, kit.cave, false, 0f, 0f);
            var reverb = cave.gameObject.AddComponent<AudioReverbZone>();
            reverb.reverbPreset = AudioReverbPreset.Cave;
            reverb.minDistance = 2.5f;
            reverb.maxDistance = 5f;
            Drips(kit, cave.position + Vector3.up * 2f, cave);
            places.Add(Place("Cave", cave.position + Vector3.up * 2.8f));

            var fight = Shape(PrimitiveType.Cube, "Battle Ground", new Vector3(8f, -0.47f, -7f), new Vector3(8f, 1f, 7f), "Battle Ground", Red);
            var fightBox = new GameObject("Battle Zone", typeof(BoxCollider)).GetComponent<BoxCollider>();
            fightBox.transform.position = fight.transform.position + Vector3.up * 1.5f;
            fightBox.size = new Vector3(8f, 3f, 7f);
            fightBox.isTrigger = true;
            fightBox.gameObject.AddComponent<AudioZone>().Configure("Player", null, null, true, 1f, 0.2f);
            places.Add(Place("Battle ground, full intensity", new Vector3(8f, 1.2f, -4f)));
            places.Add(Place("Push the crates", new Vector3(8f, 1.8f, 5f)));

            for (int i = 0; i < 4; i++)
            {
                var crate = Shape(PrimitiveType.Cube, "Crate", new Vector3(6.6f + i % 2 * 2.4f, 0.56f, 3.4f + i / 2 * 2f), Vector3.one * 1.05f, "Crate", Crate);
                crate.AddComponent<Rigidbody>().mass = 0.4f;
                CrateSound(kit, crate);
            }
            for (int i = 0; i < 5; i++)
            {
                var coin = Place("Coin", new Vector3(0f, 0.7f, -5f + i * 2.5f));
                var look = Shape(PrimitiveType.Cylinder, "Look", coin.position, new Vector3(0.55f, 0.05f, 0.55f), "Gold", Gold, false);
                look.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                look.transform.SetParent(coin, true);
                var ball = coin.gameObject.AddComponent<SphereCollider>();
                ball.isTrigger = true;
                ball.radius = 0.5f;
                Set(coin.gameObject.AddComponent<DemoCoin>(), ("sound", kit.coin), ("visual", look.transform));
            }
            var random = new System.Random(4);
            for (int i = 0; i < 26; i++)
            {
                double angle = i * Math.PI * 2 / 26;
                float far = 15f + (float)random.NextDouble() * 7f, tall = 1.5f + (float)random.NextDouble();
                var at = new Vector3((float)Math.Cos(angle) * far, 0f, (float)Math.Sin(angle) * far);
                Shape(PrimitiveType.Cylinder, "Trunk", at + Vector3.up * tall / 2f, new Vector3(0.35f, tall / 2f, 0.35f), "Wood", Wood);
                Shape(PrimitiveType.Sphere, "Leaves", at + Vector3.up * (tall + 0.8f), Vector3.one * (2f + (float)random.NextDouble()), "Leaf", Leaf, false);
            }

            var player = new GameObject("Player") { tag = "Player" };
            player.transform.position = new Vector3(0f, 0.95f, -8f);
            Shape(PrimitiveType.Capsule, "Look", player.transform.position, new Vector3(0.8f, 0.85f, 0.8f), "Hero", Hero, false).transform.SetParent(player.transform, true);
            Shape(PrimitiveType.Cube, "Visor", player.transform.position + new Vector3(0f, 0.4f, 0.3f), new Vector3(0.5f, 0.18f, 0.3f), "Rock", Rock, false).transform.SetParent(player.transform, true);
            var capsule = player.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f;
            capsule.radius = 0.4f;
            capsule.sharedMaterial = Physical("Slippery", ".physicMaterial", () => new PhysicsMaterial("Slippery")
                { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum });
            var body = player.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            player.AddComponent<Footsteps>().Configure(kit.surfaces, 1.7f, false, true, 1.4f);
            var demo = player.AddComponent<DemoPlayer>();
            Set(demo, ("view", camera), ("body", body), ("cameraOffset", new Vector3(0f, 11f, -9f)));

            SharedParts(kit, demo, camera, places);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.54f, 0.58f);
        }

        static void CrateSound(Kit kit, GameObject crate)
        {
            var sound = crate.AddComponent<SoundTrigger>();
            sound.Sound = kit.hit;
            sound.PlayOn = TriggerMoment.CollisionEnter;
        }

        static void Drips(Kit kit, Vector3 at, Transform parent)
        {
            var drips = Place("Drips", at).gameObject.AddComponent<DemoDrips>();
            drips.transform.SetParent(parent, true);
            Set(drips, ("sound", kit.drips));
        }

        // ---------- 2D ----------

        static Sprite Picture(string name, int size, Func<float, float, Color> pixel)
        {
            string path = $"{Root}/Sprites/{name}.png";
            if (!File.Exists(path))
            {
                RoomAssets.EnsureFolder(Root + "/Sprites");
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++) texture.SetPixel(x, y, pixel((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = size;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Sprite Box => Picture("Box", 128, (x, y) =>
        {
            float dx = Mathf.Max(Mathf.Abs(x) - 0.9f, 0f), dy = Mathf.Max(Mathf.Abs(y) - 0.9f, 0f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01((0.1f - Mathf.Sqrt(dx * dx + dy * dy)) * 64f));
        });
        static Sprite Disc => Picture("Disc", 128, (x, y) => new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) * 64f)));
        static Sprite Glow => Picture("Glow", 128, (x, y) => new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2f)));

        static GameObject Flat(Sprite sprite, string name, Vector2 at, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.position = at;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = go.GetComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.color = color;
            r.sortingOrder = order;
            return go;
        }

        static void Scene2D(Kit kit)
        {
            var camera = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, -4f, -10f);
            camera.orthographic = true;
            camera.orthographicSize = 7f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Grass;

            var random = new System.Random(8);
            for (int i = 0; i < 140; i++)
            {
                var at = new Vector2((float)random.NextDouble() * 50f - 25f, (float)random.NextDouble() * 40f - 20f);
                Flat(Disc, "Tuft", at, Vector2.one * (0.15f + (float)random.NextDouble() * 0.3f), Color.Lerp(Grass, Leaf, 0.25f + (float)random.NextDouble() * 0.4f), -20);
            }
            void Floor(string name, Vector2 at, Vector2 size, Color color, int surface)
            {
                var floor = Flat(Box, name, at, size, color, -10);
                var box = floor.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                if (surface >= 0) box.sharedMaterial = kit.surfaces.surfaces[surface].materials2D[0];
            }
            Floor("Stone Path", Vector2.zero, new Vector2(4f, 14f), Stone, 0);
            Floor("Wood Deck", new Vector2(8f, 4f), new Vector2(7f, 6f), Wood, 1);

            var places = new List<Transform>();
            var fire = Place("Fire", new Vector3(-8f, 4f, 0f));
            fire.gameObject.AddComponent<SoundEmitter>().Sound = kit.fire;
            Flat(Glow, "Glow", fire.position, Vector2.one * 5f, new Color(Flame.r, Flame.g, Flame.b, 0.6f), -5).transform.SetParent(fire, true);
            Flat(Box, "Log", fire.position, new Vector2(1.2f, 0.25f), Wood, 0).transform.SetParent(fire, true);
            Flat(Disc, "Flame", fire.position + Vector3.up * 0.3f, new Vector2(0.6f, 0.8f), Flame, 1).transform.SetParent(fire, true);
            Flat(Box, "Wall", new Vector2(-8f, 6.6f), new Vector2(5f, 0.6f), Rock, 0).AddComponent<BoxCollider2D>();
            places.Add(Place("Fire, muffled behind the wall", new Vector3(-8f, 5.4f, 0f)));

            var cave = Flat(Box, "Cave", new Vector2(-7.5f, -6f), new Vector2(7f, 5.5f), new Color(0.2f, 0.2f, 0.25f), -9);
            cave.AddComponent<BoxCollider2D>().isTrigger = true;
            cave.AddComponent<AudioZone>().Configure("Player", null, kit.cave, false, 0f, 0f);
            foreach (var (at, size) in new[] { (new Vector2(-11f, -6f), new Vector2(0.7f, 6f)), (new Vector2(-7.5f, -3.1f), new Vector2(7.6f, 0.7f)), (new Vector2(-7.5f, -8.9f), new Vector2(7.6f, 0.7f)) })
                Flat(Box, "Rock", at, size, Rock, 0).AddComponent<BoxCollider2D>();
            Drips(kit, new Vector3(-8f, -6f, 0f), null);
            places.Add(Place("Cave", new Vector3(-7.5f, -2.5f, 0f)));

            var fight = Flat(Box, "Battle Zone", new Vector2(8f, -5.5f), new Vector2(8f, 6f), Red, -9);
            fight.AddComponent<BoxCollider2D>().isTrigger = true;
            fight.AddComponent<AudioZone>().Configure("Player", null, null, true, 1f, 0.2f);
            places.Add(Place("Battle ground, full intensity", new Vector3(8f, -2.2f, 0f)));
            places.Add(Place("Push the crates", new Vector3(8f, 7.3f, 0f)));

            for (int i = 0; i < 4; i++)
            {
                var crate = Flat(Box, "Crate", new Vector2(6.6f + i % 2 * 2.2f, 3f + i / 2 * 1.8f), Vector2.one, Crate, 1);
                crate.AddComponent<BoxCollider2D>();
                var push = crate.AddComponent<Rigidbody2D>();
                push.gravityScale = 0f;
                push.linearDamping = push.angularDamping = 3f;
                CrateSound(kit, crate);
            }
            for (int i = 0; i < 5; i++)
            {
                var coin = Place("Coin", new Vector3(0f, -4.5f + i * 2.3f, 0f));
                var look = Flat(Disc, "Look", coin.position, Vector2.one * 0.5f, Gold, 1);
                look.transform.SetParent(coin, true);
                var ball = coin.gameObject.AddComponent<CircleCollider2D>();
                ball.isTrigger = true;
                ball.radius = 0.4f;
                Set(coin.gameObject.AddComponent<DemoCoin>(), ("sound", kit.coin), ("visual", look.transform));
            }

            var player = new GameObject("Player") { tag = "Player" };
            player.transform.position = new Vector3(0f, -6.5f, 0f);
            Flat(Disc, "Shadow", player.transform.position + Vector3.down * 0.12f, new Vector2(0.95f, 0.85f), new Color(0f, 0f, 0f, 0.3f), 2).transform.SetParent(player.transform, true);
            Flat(Disc, "Look", player.transform.position, Vector2.one * 0.85f, Hero, 3).transform.SetParent(player.transform, true);
            Flat(Box, "Visor", player.transform.position + Vector3.up * 0.1f, new Vector2(0.5f, 0.18f), Rock, 4).transform.SetParent(player.transform, true);
            player.AddComponent<CircleCollider2D>().radius = 0.42f;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            player.AddComponent<Footsteps>().Configure(kit.surfaces, 1.5f, true, false, 1f);
            var demo = player.AddComponent<DemoPlayer>();
            Set(demo, ("view", camera), ("body2D", body), ("cameraOffset", new Vector3(0f, 0f, -10f)));
            SharedParts(kit, demo, camera, places);
        }
    }
}
