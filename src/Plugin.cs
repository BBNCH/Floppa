using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Comfort.Common;
using EFT;
using EFT.HealthSystem;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace Floppa
{
    [BepInPlugin(Guid, "Floppa", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.bbnch.floppa";
        public const string Version = "1.1.1";

        internal static Plugin Instance;
        internal static ManualLogSource Log;

        internal ConfigEntry<string> FloppaName;
        internal ConfigEntry<float> XpPerHour;
        internal ConfigEntry<float> PetXp;
        internal ConfigEntry<float> PetCooldownMinutes;
        internal ConfigEntry<float> BuffStrength;
        internal ConfigEntry<float> FeedCooldownMinutes;
        internal ConfigEntry<float> XpPer10k;
        internal ConfigEntry<float> MaxFoodXp;
        internal ConfigEntry<float> MoonshineXp;
        internal ConfigEntry<bool> SpeechEnabled;
        internal ConfigEntry<float> SpeechMinSeconds;
        internal ConfigEntry<float> SpeechMaxSeconds;
        internal ConfigEntry<bool> WanderEnabled;
        internal ConfigEntry<float> WanderRadius;
        internal ConfigEntry<float> MoveSpeed;
        internal ConfigEntry<float> RandomSoundMinutes;
        internal ConfigEntry<float> Volume;
        internal ConfigEntry<bool> Unlit;
        internal ConfigEntry<float> Brightness;
        internal ConfigEntry<float> HeightOffset;
        internal ConfigEntry<bool> DebugOverlay;
        internal ConfigEntry<bool> DebugMarker;

        private string _assetDir;
        private string _saveDir;
        private string _savePath;
        private string _profileId;
        private bool _inRaid;
        private FloppaState _state;
        private ObjModel _model;
        private Material[] _materials;
        private bool _assetsFailed;

        private FloppaPet _pet;
        private Player _hideoutPlayer;
        private float _playerSeenAt = -1f;
        private float _nextAreaCheck;
        private float _nextSpeech;
        private float _nextSave;
        private float _nextBuffTick;
        private float _nextRandomSound;

        private enum MenuMode { Main, Blessing, Food }
        private MenuMode _menu;
        private bool _refreshingMenu;

        private static readonly string[] Sounds = { "randomsound", "meow", "nomnom" };
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private bool _reloadAudio;
        private float _lastAudioReload = -100f;

        private GUIStyle _hudStyle;
        private Texture2D _white;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            FloppaName = Config.Bind("1. Floppa", "Name", "Floppa", "What your floppa is called");
            BuffStrength = Config.Bind("1. Floppa", "Blessing strength", 1f,
                new ConfigDescription("Multiplier for the blessing", new AcceptableValueRange<float>(0f, 10f)));
            PetXp = Config.Bind("1. Floppa", "XP per pet", 5f,
                new ConfigDescription("XP gained from petting", new AcceptableValueRange<float>(0f, 100f)));
            PetCooldownMinutes = Config.Bind("1. Floppa", "Pet cooldown in minutes", 5f,
                new ConfigDescription("Real minutes between pets", new AcceptableValueRange<float>(0f, 120f)));
            FeedCooldownMinutes = Config.Bind("1. Floppa", "Feed cooldown in minutes", 10f,
                new ConfigDescription("Real minutes between meals", new AcceptableValueRange<float>(0f, 240f)));
            XpPer10k = Config.Bind("1. Floppa", "XP per 10k roubles of food", 8f,
                new ConfigDescription("Feeding xp scales with the food value", new AcceptableValueRange<float>(0f, 100f)));
            MaxFoodXp = Config.Bind("1. Floppa", "Max XP per meal", 80f,
                new ConfigDescription("Cap for normal food", new AcceptableValueRange<float>(3f, 1000f)));
            MoonshineXp = Config.Bind("1. Floppa", "Moonshine XP", 150f,
                new ConfigDescription("Moonshine is his favourite", new AcceptableValueRange<float>(0f, 2000f)));
            XpPerHour = Config.Bind("1. Floppa", "Growth per hour", 4f,
                new ConfigDescription("XP gained per real hour", new AcceptableValueRange<float>(0f, 200f)));

            WanderEnabled = Config.Bind("2. Behaviour", "Wander around", true, "Let the floppa roam the hideout");
            WanderRadius = Config.Bind("2. Behaviour", "Wander radius", 6f,
                new ConfigDescription("How far he roams from home in metres", new AcceptableValueRange<float>(1f, 25f)));
            MoveSpeed = Config.Bind("2. Behaviour", "Move speed", 0.6f,
                new ConfigDescription("Walking speed in metres per second", new AcceptableValueRange<float>(0.1f, 3f)));
            RandomSoundMinutes = Config.Bind("2. Behaviour", "Random sound every (minutes)", 6f,
                new ConfigDescription("Average time between random noises", new AcceptableValueRange<float>(0.5f, 60f)));
            Volume = Config.Bind("2. Behaviour", "Sound volume", 0.6f,
                new ConfigDescription("Sound volume", new AcceptableValueRange<float>(0f, 1f)));

            SpeechEnabled = Config.Bind("2. Behaviour", "Speech bubbles", true, "Let him say things");
            SpeechMinSeconds = Config.Bind("2. Behaviour", "Speech min seconds", 30f,
                new ConfigDescription("Shortest gap between random lines", new AcceptableValueRange<float>(5f, 600f)));
            SpeechMaxSeconds = Config.Bind("2. Behaviour", "Speech max seconds", 120f,
                new ConfigDescription("Longest gap between random lines", new AcceptableValueRange<float>(5f, 1200f)));

            Unlit = Config.Bind("3. Visuals", "Unlit shading", false,
                "Ignore hideout lighting if he looks too dark");
            Brightness = Config.Bind("3. Visuals", "Brightness", 1f,
                new ConfigDescription("Texture brightness", new AcceptableValueRange<float>(0.2f, 3f)));
            HeightOffset = Config.Bind("3. Visuals", "Height offset v2", 0f,
                new ConfigDescription("Moves him up or down in metres", new AcceptableValueRange<float>(-0.2f, 0.3f)));

            DebugOverlay = Config.Bind("4. Debug", "Status overlay", false, "Show stats when looking at him");
            DebugMarker = Config.Bind("4. Debug", "Locator marker", false, "Show a marker through walls");
            Button("4. Debug", "Floppa position", 10,
                ("Teleport to me", TeleportToMe),
                ("Move to hideout centre", MoveToCentre),
                ("Set home here", SetHomeHere),
                ("Log diagnostics", LogDiagnostics));
            Button("4. Debug", "Floppa stats", 9,
                ("+100 XP", () => { _state.Xp += 100; Save(); }),
                ("Next stage", NextStage),
                ("Play sound", PlayRandomSound),
                ("Say something", () => Speak("random")),
                ("Reset feed cooldown", () => { _state.LastFedTicks = 0; Save(); }),
                ("Reset", ResetFloppa));

            _assetDir = Path.Combine(Path.GetDirectoryName(Info.Location), "assets");
            _saveDir = Path.Combine(BepInEx.Paths.ConfigPath, "Floppa");
            _state = new FloppaState();

            Unlit.SettingChanged += (_, __) => RebuildMaterials();

            SpeechBubble.Load(Path.Combine(_assetDir, "lines.txt"));
            StartCoroutine(Preload());
            StartCoroutine(LoadSounds());
            AudioSettings.OnAudioConfigurationChanged += _ => _reloadAudio = true;
            SyncBuff();
            BuffStrength.SettingChanged += (_, __) => SyncBuff();

            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(InteractionPatch));
            harmony.PatchAll(typeof(OfflineRegenPatch));
            harmony.PatchAll(typeof(OfflineHealthTrackPatch));
            Log.LogInfo($"Floppa {Version} loaded");
        }

        private void Button(string section, string key, int order, params (string label, Action action)[] buttons)
        {
            Config.Bind(section, key, "", new ConfigDescription("", null, new ConfigurationManagerAttributes
            {
                Order = order,
                HideDefaultButton = true,
                CustomDrawer = _ =>
                {
                    GUILayout.BeginHorizontal();
                    foreach (var (label, action) in buttons)
                    {
                        if (!GUILayout.Button(label, GUILayout.ExpandWidth(true))) continue;
                        try { action(); }
                        catch (Exception e) { Log.LogError(e); }
                    }
                    GUILayout.EndHorizontal();
                },
            }));
        }

        private void Update()
        {
            try
            {
                var profile = CurrentProfileId();
                if (profile != null && profile != _profileId) UseProfile(profile);
                if (_profileId == null) return;
                if (_reloadAudio)
                {
                    _reloadAudio = false;
                    ReloadClips();
                }

                int stage = _state.StageIndex;
                _state.Tick(XpPerHour.Value);
                if (stage != _state.StageIndex) SyncBuff();

                var gw = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
                var player = gw != null ? gw.MainPlayer : null;
                bool inHideout = player != null && (gw is HideoutGameWorld || player is HideoutPlayer);

                if (!inHideout)
                {
                    if (_pet != null) Despawn();
                    _playerSeenAt = -1f;
                    if (player == null) EndRaid();
                    else if (!_inRaid) StartRaid();
                    if (player != null && _state.BuffActive && Time.time >= _nextBuffTick)
                    {
                        _nextBuffTick = Time.time + 1f;
                        Buffs.ApplySecond(player);
                    }
                    return;
                }

                EndRaid();
                _hideoutPlayer = player;
                // Player starts below the map while loading
                if (player.Transform.Original.position.y < -100f) { _playerSeenAt = -1f; return; }
                if (_playerSeenAt < 0f) _playerSeenAt = Time.time;
                if (_pet == null && (!ReadyToSpawn() || !Spawn(player))) return;

                _pet.Player = player.Transform.Original;
                _pet.Brightness = Brightness.Value;
                _pet.Wander = WanderEnabled.Value;
                _pet.WanderRadius = WanderRadius.Value;
                _pet.MoveSpeed = MoveSpeed.Value;
                _pet.HeightOffset = HeightOffset.Value;
                _pet.Volume = Volume.Value;
                _pet.Interacting = player.InteractableObject is FloppaInteractable;

                if (Time.time >= _nextRandomSound)
                {
                    if (_nextRandomSound > 0f) PlayRandomSound();
                    ScheduleRandomSound();
                }

                if (SpeechEnabled.Value && Time.time >= _nextSpeech)
                {
                    ScheduleSpeech();
                    if (Time.time > _quietUntil && !SpeechBubble.Showing && !_feeding && !_pet.Eating && CanSeeHim(10f)) Speak(_state.StageIndex == FloppaState.Stages.Length - 1 ? new[] { "random", "elder" } : new[] { "random" });
                }

                if (Time.time >= _nextSave)
                {
                    _nextSave = Time.time + 30f;
                    Save();
                }
            }
            catch (Exception e)
            {
                Log.LogError(e);
                enabled = false;
            }
        }

        private void OnApplicationQuit() => Save();

        private static Camera GetCamera()
        {
            var cam = Camera.main;
            if (cam != null && cam.isActiveAndEnabled) return cam;
            Camera best = null;
            foreach (var c in Camera.allCameras)
                if (c.isActiveAndEnabled && c.targetTexture == null && (best == null || c.depth > best.depth))
                    best = c;
            return best;
        }

        private IEnumerator LoadSounds()
        {
            yield return null;
            ReloadClips();
            Log.LogInfo($"Loaded {_clips.Count} sounds");
        }

        private void ReloadClips()
        {
            _lastAudioReload = Time.realtimeSinceStartup;
            foreach (var v in _voices)
                if (v != null) v.Stop();
            foreach (var name in Sounds)
            {
                var path = Path.Combine(_assetDir, name + ".wav");
                if (!File.Exists(path)) { Log.LogWarning($"Sound missing: {path}"); continue; }
                try
                {
                    var clip = WavLoader.Load(path);
                    if (_clips.TryGetValue(name, out var old) && old != null) Destroy(old);
                    _clips[name] = clip;
                }
                catch (Exception e)
                {
                    Log.LogWarning($"Couldn't load {name}.wav: {e.Message}");
                }
            }
            if (_clips.TryGetValue("nomnom", out var nom) && nom != null) FoodShow.Duration = nom.length;
        }

        private static string CurrentProfileId()
        {
            try
            {
                if (!TarkovApplication.Exist(out var app)) return null;
                return app.GetClientBackEndSession()?.Profile?.Id;
            }
            catch
            {
                return null;
            }
        }

        private void UseProfile(string id)
        {
            if (_pet != null) Despawn();
            else Save();
            _profileId = id;
            Directory.CreateDirectory(_saveDir);
            _savePath = Path.Combine(_saveDir, id + ".txt");
            if (!File.Exists(_savePath))
            {
                foreach (var oldName in new[] { "Floppa.save.txt", "FloppaCube.save.txt" })
                {
                    var oldPath = Path.Combine(BepInEx.Paths.ConfigPath, oldName);
                    if (!File.Exists(oldPath)) continue;
                    File.Move(oldPath, _savePath);
                    Log.LogInfo($"Moved {oldName} to profile {id}");
                    break;
                }
            }
            _state = FloppaState.Load(_savePath);
            _menu = MenuMode.Main;
            SyncBuff();
            Log.LogInfo($"Loaded the floppa of profile {id} ({_state.CurrentStage.Title}, {_state.Xp:0} XP)");
        }

        private void StartRaid()
        {
            _inRaid = true;
            Buffs.Restored = 0f;
            if (_state.BuffActive) Log.LogInfo($"Blessing in raid: {Buffs.Title(_state.Buff)} x{Buffs.Strength:0.00}");
        }

        private void EndRaid()
        {
            if (!_inRaid) return;
            _inRaid = false;
            if (Buffs.Restored > 0f) Log.LogInfo($"Blessing restored {Buffs.Restored:0.0} {Buffs.Unit(_state.Buff)} this raid");
        }

        private bool ReadyToSpawn()
        {
            if (_model == null || _materials == null) return false;
            if (_state.HasPosition && _state.Y > -100f) return true;
            if (Time.time - _playerSeenAt > 1f) return true;
            if (Time.time < _nextAreaCheck) return false;
            _nextAreaCheck = Time.time + 0.1f;
            return FindObjectOfType<EFT.Hideout.HideoutArea>() != null;
        }

        private IEnumerator Preload()
        {
            yield return null;
            try
            {
                _model = ObjLoader.Load(Path.Combine(_assetDir, "FloppaCube.obj"));
                _materials = BuildMaterials();
                Log.LogInfo($"Loaded floppa mesh: {_model.Mesh.vertexCount} vertices, {_model.Submeshes.Count} parts.");
            }
            catch (Exception e)
            {
                _assetsFailed = true;
                Log.LogError($"Could not load floppa assets from {_assetDir}: {e}");
            }
        }

        private void ScheduleSpeech()
        {
            float min = SpeechMinSeconds.Value, max = Mathf.Max(min, SpeechMaxSeconds.Value);
            _nextSpeech = Time.time + UnityEngine.Random.Range(min, max);
        }

        private bool CanSeeHim(float range)
        {
            var cam = GetCamera();
            if (_pet == null || cam == null) return false;
            var from = cam.transform.position;
            var to = _pet.Center;
            if (Vector3.Distance(from, to) > range) return false;
            foreach (var hit in Physics.RaycastAll(from, (to - from).normalized, Vector3.Distance(from, to), FloppaPet.ObstacleMask, QueryTriggerInteraction.Ignore))
            {
                var t = hit.collider.transform;
                if (t.IsChildOf(_pet.transform) || (_hideoutPlayer != null && t.IsChildOf(_hideoutPlayer.Transform.Original))) continue;
                return false;
            }
            return true;
        }

        private void Speak(params string[] sections) => Speak(true, sections);

        private void Speak(bool meow, params string[] sections)
        {
            if (_pet == null) return;
            var line = SpeechBubble.Pick(sections);
            if (line == null) return;
            SpeechBubble.Say(line);
            if (meow) Meow();
        }

        private void Meow() => PlaySound("meow", 0.5f);

        private readonly List<AudioSource> _voices = new List<AudioSource>();
        private GameObject _audioObject;

        private void PlaySound(string name, float scale, bool retry = true)
        {
            if (_pet == null || !_clips.TryGetValue(name, out var clip) || clip == null) return;
            var source = GetVoice();
            float falloff = 1f;
            if (_hideoutPlayer != null)
            {
                float d = Vector3.Distance(_hideoutPlayer.Transform.Original.position, _pet.transform.position);
                falloff = Mathf.Clamp01(1f - (d - 1.5f) / 16.5f);
            }
            source.Stop();
            source.clip = clip;
            source.volume = Volume.Value * scale * falloff;
            source.pitch = 1f;
            source.Play();
            if (source.isPlaying || !retry) return;
            if (Time.realtimeSinceStartup - _lastAudioReload < 5f)
            {
                Log.LogWarning($"Sound {name} would not play");
                return;
            }
            Log.LogWarning($"Sound {name} would not play so the sounds were reloaded");
            ReloadClips();
            PlaySound(name, scale, false);
        }

        private AudioSource GetVoice()
        {
            _voices.RemoveAll(v => v == null);
            var source = _voices.FirstOrDefault(v => !v.isPlaying);
            if (source != null) return source;
            if (_voices.Count >= 4) return _voices[0];
            if (_audioObject == null)
            {
                _audioObject = new GameObject("FloppaAudio");
                DontDestroyOnLoad(_audioObject);
            }
            source = _audioObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.priority = 0;
            source.bypassEffects = true;
            source.bypassListenerEffects = true;
            source.bypassReverbZones = true;
            _voices.Add(source);
            return source;
        }

        private void ScheduleRandomSound()
        {
            float avg = RandomSoundMinutes.Value * 60f;
            _nextRandomSound = Time.time + UnityEngine.Random.Range(avg * 0.4f, avg * 1.6f);
        }

        private TimeSpan PetCooldownLeft()
        {
            if (_state.LastPetTicks <= 0) return TimeSpan.Zero;
            var left = new DateTime(_state.LastPetTicks, DateTimeKind.Utc) + TimeSpan.FromMinutes(PetCooldownMinutes.Value) - DateTime.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        private void Pet()
        {
            if (PetCooldownLeft() > TimeSpan.Zero || _feeding || (_pet != null && _pet.Eating)) return;
            _quietUntil = Time.time + 8f;
            _state.LastPetTicks = DateTime.UtcNow.Ticks;
            int stage = _state.StageIndex;
            _state.Xp += PetXp.Value;
            if (stage != _state.StageIndex) SyncBuff();
            Speak("pet");
            Save();
        }

        private void PlayRandomSound()
        {
            PlaySound("randomsound", 1f);
        }

        private bool Spawn(Player player)
        {
            if (_assetsFailed || _model == null || _materials == null) return false;

            var go = new GameObject("Floppa");
            _pet = go.AddComponent<FloppaPet>();
            _pet.Init(_model.Mesh, _materials, _state, PickVisibleLayer());

            if (_state.HasPosition && _state.Y > -100f)
            {
                var saved = new Vector3(_state.X, _state.Y, _state.Z);
                if (_pet.FloorAt(saved, saved.y, 0.3f, out var floor)) saved = floor;
                go.transform.SetPositionAndRotation(saved, Quaternion.Euler(0, _state.Yaw, 0));
                if (!_state.HasHome) SetHome(go.transform.position);
            }
            else if (!PlaceAtCentre(player))
            {
                PlaceInFrontOf(player);
            }
            _pet.Home = new Vector3(_state.HomeX, _state.HomeY, _state.HomeZ);
            ReloadClips();
            ScheduleRandomSound();
            ScheduleSpeech();
            SpeechBubble.Clear();

            Log.LogInfo($"Spawned at {go.transform.position}, home {_pet.Home} ({_state.CurrentStage.Title}).");
            return true;
        }

        private void Despawn()
        {
            if (_pet != null)
            {
                Save();
                Destroy(_pet.gameObject);
            }
            _pet = null;
            _hideoutPlayer = null;
        }

        private static int PickVisibleLayer()
        {
            var cam = GetCamera();
            if (cam == null || (cam.cullingMask & 1) != 0) return 0;
            foreach (var r in FindObjectsOfType<MeshRenderer>())
                if (r.isVisible && (cam.cullingMask & (1 << r.gameObject.layer)) != 0)
                    return r.gameObject.layer;
            return 0;
        }

        private void PlaceInFrontOf(Player player)
        {
            var origin = player.Transform.Original.position;
            var cam = GetCamera();
            var fwd = cam != null ? cam.transform.forward : player.Transform.Original.forward;
            fwd.y = 0;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            var probe = origin + fwd * 1.4f;
            var pos = new Vector3(probe.x, origin.y, probe.z);
            if (_pet.FloorAt(new Vector3(probe.x, origin.y, probe.z), origin.y, 0.5f, out var floor)) pos = floor;

            _pet.StopMoving();
            _pet.transform.position = pos;
            _pet.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
            _state.HasPosition = true;
            SetHome(pos);
            Save();
        }

        private bool PlaceAtCentre(Player player)
        {
            float floorY = player.Transform.Original.position.y;
            var sum = Vector3.zero;
            int n = 0;
            foreach (var area in FindObjectsOfType<EFT.Hideout.HideoutArea>())
            {
                var p = area.transform.position;
                if (Mathf.Abs(p.y - floorY) > 4f) continue;
                sum += p;
                n++;
            }
            if (n == 0) { Log.LogWarning("No hideout areas found yet; placing in front of the player instead."); return false; }
            var centre = sum / n;

            int mask = Physics.DefaultRaycastLayers;
            foreach (var name in new[] { "Interactive", "Loot", "Deadbody", "Triggers", "Player", "Water", "UI" })
            {
                int l = LayerMask.NameToLayer(name);
                if (l >= 0) mask &= ~(1 << l);
            }
            float clearance = Mathf.Max(0.35f, _state.CurrentStage.HalfSize + 0.1f);

            for (float r = 0f; r <= 10f; r += 0.5f)
            {
                int steps = r == 0f ? 1 : 12;
                for (int i = 0; i < steps; i++)
                {
                    float a = i * Mathf.PI * 2f / steps;
                    var probe = new Vector3(centre.x + Mathf.Cos(a) * r, floorY + 1.6f, centre.z + Mathf.Sin(a) * r);
                    if (!_pet.FloorAt(new Vector3(probe.x, floorY, probe.z), floorY, 0.4f, out var point)) continue;
                    if (Physics.CheckSphere(point + Vector3.up * (clearance + 0.1f), clearance, mask, QueryTriggerInteraction.Ignore)) continue;

                    _pet.StopMoving();
                    _pet.transform.position = point;
                    _pet.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                    _state.HasPosition = true;
                    SetHome(point);
                    Save();
                    Log.LogInfo($"Placed in the hideout centre at {point} (centre of {n} areas: {centre}).");
                    return true;
                }
            }
            Log.LogWarning("Couldn't find open floor near the hideout centre.");
            return false;
        }

        private void MoveToCentre()
        {
            if (_pet == null || _hideoutPlayer == null) { Log.LogWarning("Move to centre: you're not in the hideout."); return; }
            PlaceAtCentre(_hideoutPlayer);
        }

        private void SetHome(Vector3 p)
        {
            _state.HasHome = true;
            _state.HomeX = p.x;
            _state.HomeY = p.y;
            _state.HomeZ = p.z;
            if (_pet != null) _pet.Home = p;
        }

        private void RebuildMaterials()
        {
            _materials = null;
            if (_pet == null || _model == null) return;
            _materials = BuildMaterials();
            _pet.Renderer.sharedMaterials = _materials;
        }

        private Material[] BuildMaterials()
        {
            var mats = new Material[_model.Submeshes.Count];
            for (int i = 0; i < mats.Length; i++)
            {
                var sm = _model.Submeshes[i];
                bool cutout = sm.AlphaTexture != null;
                Shader shader = cutout
                    ? FindShader(Unlit.Value
                        ? new[] { "Unlit/Transparent Cutout", "Legacy Shaders/Transparent/Cutout/Diffuse", "Sprites/Default" }
                        : new[] { "Legacy Shaders/Transparent/Cutout/Diffuse", "Transparent/Cutout/Diffuse", "Unlit/Transparent Cutout", "Sprites/Default" })
                    : FindShader(Unlit.Value
                        ? new[] { "Unlit/Texture", "Legacy Shaders/Diffuse", "Sprites/Default" }
                        : new[] { "Legacy Shaders/Diffuse", "Diffuse", "Standard", "Unlit/Texture", "Sprites/Default" });
                if (shader == null) throw new Exception("No usable shader found in this game build.");

                var mat = new Material(shader) { name = "Floppa_" + sm.Material };
                if (sm.DiffuseTexture != null) mat.mainTexture = LoadTexture(sm.DiffuseTexture, sm.AlphaTexture);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.5f);
                mats[i] = mat;
                Log.LogInfo($"Material {sm.Material}: shader '{shader.name}'.");
            }
            return mats;
        }

        private static Shader FindShader(string[] names)
        {
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        private Texture2D LoadTexture(string file, string alphaFile)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            tex.LoadImage(File.ReadAllBytes(Path.Combine(_assetDir, file)));
            tex.name = file;

            if (alphaFile != null && File.Exists(Path.Combine(_assetDir, alphaFile)))
            {
                var alpha = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                alpha.LoadImage(File.ReadAllBytes(Path.Combine(_assetDir, alphaFile)));
                if (alpha.width == tex.width && alpha.height == tex.height)
                {
                    var px = tex.GetPixels32();
                    var ap = alpha.GetPixels32();
                    for (int i = 0; i < px.Length; i++)
                    {
                        byte mask = (byte)((ap[i].r + ap[i].g + ap[i].b) / 3);
                        px[i].a = (byte)Math.Min(px[i].a, mask);
                    }
                    tex.SetPixels32(px);
                }
                Destroy(alpha);
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply(true, true);
            return tex;
        }

        internal AvailableInteractionState BuildActions(GamePlayerOwner owner)
        {
            if (!_refreshingMenu) _menu = MenuMode.Main;
            var state = new AvailableInteractionState();
            if (state.Actions == null) state.Actions = new List<InteractionAction>();
            var list = state.Actions;
            string name = FloppaName.Value;

            void Add(string label, Action action, bool disabled = false) =>
                list.Add(new InteractionAction { Name = label, Action = action, Disabled = disabled });

            if (_menu == MenuMode.Food)
            {
                var foods = Feeding.Choices(FoodXp, 8);
                if (foods.Count == 0) Add("No food or drinks in your stash", () => { }, true);
                foreach (var f in foods)
                {
                    var food = f;
                    string label = food.Count > 1 ? $"{food.Name} x{food.Count}" : food.Name;
                    if (food.Favourite) label += " (favourite)";
                    Add($"{label} - {food.Xp:0} XP", () => { _menu = MenuMode.Main; Feed(food.Item); Refresh(owner); });
                }
                Add("Back", () => { _menu = MenuMode.Main; Refresh(owner); });
                return state;
            }

            if (_menu == MenuMode.Blessing)
            {
                foreach (var b in Buffs.Choices)
                {
                    var choice = b;
                    string mark = _state.Buff == b ? " (current)" : "";
                    Add(Buffs.Title(b) + mark, () =>
                    {
                        _state.Buff = choice;
                        _menu = MenuMode.Main;
                        SyncBuff();
                        Save();
                        Refresh(owner);
                    });
                }
                Add(_state.Buff == BuffType.None ? "No blessing (current)" : "No blessing", () =>
                {
                    _state.Buff = BuffType.None;
                    _menu = MenuMode.Main;
                    SyncBuff();
                    Save();
                    Refresh(owner);
                });
                Add("Back", () => { _menu = MenuMode.Main; Refresh(owner); });
                return state;
            }

            var wait = PetCooldownLeft();
            Add(wait > TimeSpan.Zero ? $"Pet {name} (again in {Math.Ceiling(wait.TotalMinutes)}m)" : $"Pet {name}", () => { Pet(); Refresh(owner); }, wait > TimeSpan.Zero);

            var hungry = FeedCooldownLeft();
            Add(hungry > TimeSpan.Zero ? $"Feed {name} (ready in {Math.Ceiling(hungry.TotalMinutes)}m)" : $"Feed {name}",
                () => { _menu = MenuMode.Food; Refresh(owner); }, hungry > TimeSpan.Zero || _feeding);

            string blessing = _state.Buff == BuffType.None ? "choose one" : Buffs.Title(_state.Buff);
            Add($"Blessing: {blessing}", () => { _menu = MenuMode.Blessing; Refresh(owner); });

            string growth = _state.NextStageXp > 0 ? $"{(int)_state.Xp}/{(int)_state.NextStageXp} XP" : "fully grown";
            Add($"{name} - {_state.CurrentStage.Title} - {growth}", () => { }, true);
            return state;
        }

        private bool _feeding;
        private float _quietUntil;

        private TimeSpan FeedCooldownLeft()
        {
            if (_state.LastFedTicks <= 0) return TimeSpan.Zero;
            var left = new DateTime(_state.LastFedTicks, DateTimeKind.Utc) + TimeSpan.FromMinutes(FeedCooldownMinutes.Value) - DateTime.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        private float FoodXp(EFT.InventoryLogic.Item item)
        {
            if (item.StringTemplateId == Feeding.MoonshineId) return MoonshineXp.Value;
            int price = item.Template != null ? item.Template.CreditsPrice : 0;
            return Mathf.Clamp(price / 10000f * XpPer10k.Value, 3f, MaxFoodXp.Value);
        }

        private void Feed(EFT.InventoryLogic.Item item)
        {
            if (_feeding || FeedCooldownLeft() > TimeSpan.Zero || !Feeding.CanEat(item)) return;
            _feeding = true;
            _quietUntil = Time.time + FoodShow.Duration + 12f;
            float xp = FoodXp(item);
            string reaction = Feeding.Reaction(item);
            string food = item.ShortName.Localized();
            Feeding.Eat(item, ok =>
            {
                _feeding = false;
                if (!ok) return;
                int stage = _state.StageIndex;
                _state.Xp += xp;
                _state.LastFedTicks = DateTime.UtcNow.Ticks;
                if (stage != _state.StageIndex) SyncBuff();
                if (_pet != null)
                {
                    _pet.StopMoving();
                    _pet.EatingUntil = Time.time + FoodShow.Duration;
                    StartCoroutine(FoodShow.Play(item, _pet, () => PlaySound("nomnom", 1f), () => Speak(false, reaction)));
                }
                Save();
                Log.LogInfo($"Ate {food} for {xp:0.0} XP");
            });
        }

        private void Refresh(GamePlayerOwner owner)
        {
            if (owner == null) return;
            _refreshingMenu = true;
            try
            {
                var handler = AccessTools.Method(owner.GetType(), "InteractionsChangedHandler");
                if (handler != null)
                {
                    handler.Invoke(owner, null);
                    return;
                }
                var field = AccessTools.Field(typeof(GamePlayerOwner), "AvailableInteractionState");
                var bindable = field?.GetValue(owner);
                var newState = BuildActions(owner);
                newState.DefaultSelected();
                bindable?.GetType().GetProperty("Value")?.SetValue(bindable, newState);
            }
            catch (Exception e)
            {
                Log.LogWarning("Could not refresh interaction menu: " + e.Message);
            }
            finally
            {
                _refreshingMenu = false;
            }
        }

        private void SyncBuff()
        {
            Buffs.Active = _state.Buff;
            Buffs.Strength = _state.BuffStageMultiplier * BuffStrength.Value;
            Buffs.Recalculate();
        }

        private void Save()
        {
            if (_savePath == null) return;
            try
            {
                if (_pet != null)
                {
                    var t = _pet.transform;
                    _state.X = t.position.x;
                    _state.Y = t.position.y;
                    _state.Z = t.position.z;
                    _state.Yaw = t.eulerAngles.y;
                    _state.HasPosition = true;
                }
                _state.Save(_savePath);
            }
            catch (Exception e)
            {
                Log.LogWarning("Could not save floppa: " + e.Message);
            }
        }

        private void TeleportToMe()
        {
            if (_pet == null || _hideoutPlayer == null) { Log.LogWarning("Teleport: you're not in the hideout."); return; }
            PlaceInFrontOf(_hideoutPlayer);
            Log.LogInfo($"Teleported to {_pet.transform.position}; home reset there.");
        }

        private void SetHomeHere()
        {
            if (_hideoutPlayer == null) { Log.LogWarning("Set home: you're not in the hideout."); return; }
            SetHome(_hideoutPlayer.Transform.Original.position);
            Save();
            Log.LogInfo($"Home set to {_hideoutPlayer.Transform.Original.position}.");
        }

        private void NextStage()
        {
            float next = _state.NextStageXp;
            if (next > 0) _state.Xp = next;
            SyncBuff();
            Save();
        }

        private void ResetFloppa()
        {
            var keep = _pet != null;
            _state = new FloppaState();
            if (_pet != null) Destroy(_pet.gameObject);
            _pet = null;
            Save();
            SyncBuff();
            if (keep && _hideoutPlayer != null) Spawn(_hideoutPlayer);
        }

        private void LogDiagnostics()
        {
            var cam = GetCamera();
            Log.LogInfo("--- Floppa diagnostics ---");
            Log.LogInfo($"Profile {_profileId}, save {_savePath}");
            Log.LogInfo($"In hideout: {_hideoutPlayer != null}, spawned: {_pet != null}, stage: {_state.CurrentStage.Title}, xp {_state.Xp:0.0}, blessing {_state.Buff} x{Buffs.Strength:0.00}");
            OfflineHealthController.CalculateRegenBaseRatesPerSecond(out var bh, out var be, out var bw);
            OfflineHealthController.CalculateRegenRatesPerSecond(out var h, out var e, out var w);
            Log.LogInfo($"Out of raid regen per second: health {bh:0.0000} -> {h:0.0000}, energy {be:0.0000} -> {e:0.0000}, hydration {bw:0.0000} -> {w:0.0000}");
            if (_pet != null)
            {
                var r = _pet.Renderer;
                Log.LogInfo($"Floor under him: {_pet.DescribeFloor()}");
                Log.LogInfo($"Position {_pet.transform.position}, home {_pet.Home}, moving {_pet.IsMoving}, interacting {_pet.Interacting}, size {_pet.HalfSize * 2f:0.00} m");
                if (_hideoutPlayer != null) Log.LogInfo($"Player at {_hideoutPlayer.Transform.Original.position}, distance {Vector3.Distance(_hideoutPlayer.Transform.Original.position, _pet.transform.position):0.00} m");
                Log.LogInfo($"Renderer visible {r.isVisible}, enabled {r.enabled}, layer {r.gameObject.layer} ({LayerMask.LayerToName(r.gameObject.layer)}), bounds {r.bounds}");
                foreach (var m in r.sharedMaterials) Log.LogInfo($"  material {m?.name} shader {m?.shader?.name} supported {m?.shader?.isSupported}");
            }
            if (cam != null)
                Log.LogInfo($"Camera '{cam.name}' at {cam.transform.position}, cullingMask 0x{cam.cullingMask:X8}, renders floppa layer: {_pet != null && (cam.cullingMask & (1 << _pet.Renderer.gameObject.layer)) != 0}");
        }

        private void OnGUI()
        {
            if (_pet == null) return;
            var cam = GetCamera();
            if (cam == null) return;
            SpeechBubble.Draw(cam, _pet.Center + Vector3.up * (_pet.HalfSize * 2.2f));
            if (!DebugMarker.Value && !DebugOverlay.Value) return;
            if (_hudStyle == null)
            {
                _white = Texture2D.whiteTexture;
                _hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
                _hudStyle.normal.textColor = Color.white;
            }

            if (DebugMarker.Value)
            {
                var sp = cam.WorldToScreenPoint(_pet.Center);
                if (sp.z > 0)
                {
                    float d = Vector3.Distance(cam.transform.position, _pet.Center);
                    GUI.Label(new Rect(sp.x - 60, Screen.height - sp.y - 10, 200, 22), $"<color=#ffcc33>◆ {FloppaName.Value} {d:0.0} m</color>", _hudStyle);
                }
            }

            if (DebugOverlay.Value)
            {
                var to = _pet.Center - cam.transform.position;
                if (to.magnitude > 4f || Vector3.Angle(cam.transform.forward, to) > 15f) return;
                var box = new Rect(Screen.width / 2f - 150, Screen.height * 0.65f, 300, 70);
                GUI.color = new Color(0, 0, 0, 0.6f);
                GUI.DrawTexture(box, _white);
                GUI.color = Color.white;
                GUI.Label(new Rect(box.x + 10, box.y + 6, 290, 84),
                    $"<b>{FloppaName.Value}</b> · {_state.CurrentStage.Title}\n" +
                    $"XP {_state.Xp:0} · Age {_state.AgeDays}d\n" +
                    $"Blessing {Buffs.Title(_state.Buff)} x{Buffs.Strength:0.00}", _hudStyle);
            }
        }
    }
}
