using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AudioCenter.Demo
{
    /// <summary>On-screen controls for the demo. Also shows how little code each feature takes.</summary>
    [AddComponentMenu(""), RequireComponent(typeof(UIDocument))]
    public sealed class DemoPanel : MonoBehaviour
    {
        [SerializeField] DemoPlayer player;
        [SerializeField] Camera view;
        [SerializeField] MusicTrack calm, battle;
        [SerializeField] SoundEvent stinger, explosion, hover, click;
        [SerializeField] List<SoundEvent> lines = new List<SoundEvent>();
        [SerializeField] List<AudioBus> buses = new List<AudioBus>();
        [SerializeField] MixState muffled;
        [SerializeField] List<Transform> places = new List<Transform>();

        static readonly Color Ink = new Color(0.95f, 0.94f, 0.91f), Dim = new Color(0.74f, 0.75f, 0.74f);
        static readonly Color Back = new Color(0.09f, 0.11f, 0.12f, 0.92f), Button_ = new Color(0.2f, 0.24f, 0.26f);
        static readonly Color Accent = new Color(0.95f, 0.42f, 0.3f);

        readonly List<VisualElement> beats = new List<VisualElement>();
        readonly List<Label> tags = new List<Label>();
        VisualElement root;
        Label caption;
        Slider intensity;
        float captionUntil;
        int line;

        void OnEnable()
        {
            Build(GetComponent<UIDocument>().rootVisualElement);
            GameAudio.CaptionStarted += ShowCaption;
        }

        void OnDisable() => GameAudio.CaptionStarted -= ShowCaption;

        void Start()
        {
            GameAudio.Music.Intensity = 0f;
            calm.Play();
        }

        void Build(VisualElement document)
        {
            root = document;
            root.Clear();
            root.style.flexGrow = 1;
            root.pickingMode = PickingMode.Ignore;

            // Everything behind the panel is ground to walk on.
            var ground = new VisualElement();
            ground.StretchToParentSize();
            bool held = false;
            ground.RegisterCallback<PointerDownEvent>(e => { held = true; Walk(e.position); });
            ground.RegisterCallback<PointerMoveEvent>(e => { if (held) Walk(e.position); });
            ground.RegisterCallback<PointerUpEvent>(_ => held = false);
            ground.RegisterCallback<PointerLeaveEvent>(_ => held = false);
            root.Add(ground);

            foreach (var place in places)
            {
                var tag = Text(place.name, 13, Ink);
                tag.style.position = Position.Absolute;
                tag.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
                Pad(tag, 3, 8);
                Round(tag, 4);
                tag.pickingMode = PickingMode.Ignore;
                root.Add(tag);
                tags.Add(tag);
            }

            var panel = new VisualElement();
            panel.style.position = Position.Absolute;
            panel.style.left = panel.style.top = 16;
            panel.style.width = 290;
            panel.style.backgroundColor = Back;
            Pad(panel, 14, 16);
            Round(panel, 10);
            root.Add(panel);
            panel.Add(Text("Audio Center demo", 19, Ink, true));
            panel.Add(Text("Walk with WASD, the arrow keys, or by clicking the ground.", 12, Dim));

            Heading(panel, "Music");
            var row = Row(panel);
            Button(row, "Calm", () => calm.Play());
            Button(row, "Battle", () => battle.Play());
            Button(row, "Stop", () => GameAudio.Music.Stop());
            Button(row, "Stinger", () => GameAudio.Music.Stinger(stinger));
            var lights = Row(panel);
            for (int i = 0; i < 4; i++)
            {
                var light = new VisualElement();
                light.style.flexGrow = 1;
                light.style.height = 6;
                light.style.marginRight = light.style.marginTop = 4;
                Round(light, 3);
                lights.Add(light);
                beats.Add(light);
            }
            intensity = Slide(panel, "Intensity", 0f, v => GameAudio.Music.Intensity = v);

            Heading(panel, "Sounds");
            row = Row(panel);
            Button(row, "Explosion", () => Explode());
            Button(row, "40 at once", () => { for (int i = 0; i < 40; i++) Explode(); });
            Button(row, "Speak", () => GameAudio.Dialogue.Say(lines[line++ % lines.Count]));

            Heading(panel, "Mix");
            foreach (var bus in buses)
                // Squared, because hearing is not linear.
                Slide(panel, bus.name, Mathf.Sqrt(bus.Volume), v => bus.Volume = v * v);
            row = Row(panel);
            Toggle(row, "Muffle", on => { if (on) muffled.Push(); else muffled.Pop(); });
            Toggle(row, "Slow motion", on => Time.timeScale = on ? 0.4f : 1f);
            Toggle(row, "Pause", on => GameAudio.Paused = on);

            caption = Text("", 17, Ink);
            caption.style.position = Position.Absolute;
            caption.style.bottom = 36;
            caption.style.left = caption.style.right = 320;
            caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            caption.style.backgroundColor = new Color(0f, 0f, 0f, 0.75f);
            caption.style.display = DisplayStyle.None;
            caption.pickingMode = PickingMode.Ignore;
            Pad(caption, 8, 14);
            Round(caption, 6);
            root.Add(caption);
        }

        void OnDestroy() => Time.timeScale = 1f;

        // Panel points start at the top left and screen points at the bottom left.
        void Walk(Vector2 point)
        {
            var size = root.layout.size;
            player.WalkTo(new Vector2(point.x / size.x * view.pixelWidth, (1f - point.y / size.y) * view.pixelHeight));
        }

        void Explode()
        {
            var off = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(3f, 12f);
            explosion.Play(player.transform.position + (explosion.space == SpaceMode.World2D ? new Vector3(off.x, off.y) : new Vector3(off.x, 0f, off.y)));
        }

        void ShowCaption(Caption c)
        {
            caption.text = c.Text;
            caption.style.display = DisplayStyle.Flex;
            captionUntil = Time.unscaledTime + Mathf.Max(2f, c.Duration);
        }

        void Update()
        {
            if (Time.unscaledTime > captionUntil) caption.style.display = DisplayStyle.None;
            intensity.SetValueWithoutNotify(GameAudio.Music.Intensity);
            int beat = GameAudio.Music.IsPlaying ? (int)GameAudio.Music.BeatPosition % beats.Count : -1;
            for (int i = 0; i < beats.Count; i++) beats[i].style.backgroundColor = i == beat ? Accent : Button_;
        }

        void LateUpdate()
        {
            for (int i = 0; i < tags.Count; i++)
            {
                var point = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, places[i].position, view);
                tags[i].style.left = point.x - tags[i].layout.width / 2f;
                tags[i].style.top = point.y - tags[i].layout.height;
            }
        }

        // ---------- Building blocks ----------

        static Label Text(string text, int size, Color color, bool bold = false)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.Normal;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        static void Heading(VisualElement parent, string text)
        {
            var label = Text(text, 14, Ink, true);
            label.style.marginTop = 14;
            label.style.marginBottom = 4;
            parent.Add(label);
        }

        static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 2;
            parent.Add(row);
            return row;
        }

        Button Button(VisualElement parent, string text, Action action)
        {
            var b = new Button(() => { click.Play(); action(); }) { text = text };
            b.style.flexGrow = 1;
            b.style.height = 30;
            b.style.marginLeft = 0;
            b.style.marginRight = 4;
            b.style.color = Ink;
            b.style.backgroundColor = Button_;
            b.style.fontSize = 12;
            b.style.paddingLeft = b.style.paddingRight = 4;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
            Round(b, 5);
            b.RegisterCallback<PointerEnterEvent>(_ => hover.Play());
            parent.Add(b);
            return b;
        }

        void Toggle(VisualElement parent, string text, Action<bool> changed)
        {
            bool on = false;
            Button b = null;
            b = Button(parent, text, () =>
            {
                on = !on;
                b.style.backgroundColor = on ? Accent : Button_;
                b.style.color = on ? Color.black : Ink;
                changed(on);
            });
        }

        static Slider Slide(VisualElement parent, string text, float value, Action<float> changed)
        {
            var slider = new Slider(text, 0f, 1f) { value = value };
            slider.labelElement.style.minWidth = 78;
            slider.labelElement.style.color = Dim;
            slider.labelElement.style.fontSize = 12;
            slider.style.marginLeft = 0;
            slider.RegisterValueChangedCallback(e => changed(e.newValue));
            parent.Add(slider);
            return slider;
        }

        static void Pad(VisualElement e, float vertical, float horizontal)
        {
            e.style.paddingTop = e.style.paddingBottom = vertical;
            e.style.paddingLeft = e.style.paddingRight = horizontal;
        }

        static void Round(VisualElement e, float radius) =>
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius =
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
    }
}
