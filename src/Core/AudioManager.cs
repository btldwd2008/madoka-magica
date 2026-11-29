using Godot;
using System;
using System.Collections.Generic;

namespace MadokaMagica.Core;

/// <summary>
/// 音频管理器：BGM/SE/Voice 分轨控制、池化播放、淡入淡出
/// </summary>
[GlobalClass]
public partial class AudioManager : Node
{
    public static AudioManager Instance { get; private set; }
    
    private readonly Dictionary<string, AudioStream> _bgmCache = new();
    private readonly Dictionary<string, AudioStream> _seCache = new();
    private readonly Dictionary<string, AudioStream> _voiceCache = new();
    
    private AudioStreamPlayer _bgmPlayer;
    private AudioStreamPlayer _bgmNextPlayer; // 用于交叉淡入
    private readonly Queue<AudioStreamPlayer> _sePool = new();
    private readonly Queue<AudioStreamPlayer> _voicePool = new();
    private const int PoolSize = 16;
    
    public override void _Notification(int what)
    {
        if (what == NotificationSceneInstantiated)
        {
            Instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }
    }
    
    public void Initialize()
    {
        // 创建音频总线（如果不存在）
        EnsureBuses();
        
        // BGM 播放器
        _bgmPlayer = new AudioStreamPlayer { Bus = "BGM", Autoplay = false };
        _bgmNextPlayer = new AudioStreamPlayer { Bus = "BGM", Autoplay = false };
        AddChild(_bgmPlayer);
        AddChild(_bgmNextPlayer);
        
        // SE 池
        for (int i = 0; i < PoolSize; i++)
        {
            var player = new AudioStreamPlayer { Bus = "SE", Autoplay = false };
            AddChild(player);
            _sePool.Enqueue(player);
        }
        
        // Voice 池
        for (int i = 0; i < PoolSize; i++)
        {
            var player = new AudioStreamPlayer { Bus = "Voice", Autoplay = false };
            AddChild(player);
            _voicePool.Enqueue(player);
        }
        
        // 应用配置音量
        Config.Instance.ApplyVolumes();
        
        GD.Print("[AudioManager] 初始化完成");
    }
    
    private void EnsureBuses()
    {
        var buses = new[] { "Master", "BGM", "SE", "Voice" };
        foreach (var bus in buses)
        {
            if (AudioServer.GetBusIndex(bus) == -1)
            {
                int idx = AudioServer.GetBusCount();
                AudioServer.AddBus(idx);
                AudioServer.SetBusName(idx, bus);
            }
        }
        // 设置总线层级：Master <- BGM/SE/Voice
        AudioServer.SetBusSend((int)AudioServer.GetBusIndex("BGM"), (int)AudioServer.GetBusIndex("Master"));
        AudioServer.SetBusSend((int)AudioServer.GetBusIndex("SE"), (int)AudioServer.GetBusIndex("Master"));
        AudioServer.SetBusSend((int)AudioServer.GetBusIndex("Voice"), (int)AudioServer.GetBusIndex("Master"));
    }
    
    // ===== BGM =====
    
    public void PlayBGM(string resourcePath, float fadeTime = 1.0f, bool loop = true)
    {
        var stream = LoadStream(resourcePath, _bgmCache);
        if (stream == null) return;
        
        if (_bgmPlayer.Playing)
        {
            // 交叉淡入
            _bgmNextPlayer.Stream = stream;
            _bgmNextPlayer.Play();
            
            var tween = CreateTween();
            tween.TweenProperty(_bgmPlayer, "volume_db", -80f, fadeTime)
                 .SetEase(Tween.EaseType.Out)
                 .SetTrans(Tween.TransitionType.Quad);
            tween.TweenProperty(_bgmNextPlayer, "volume_db", 0f, fadeTime)
                 .SetEase(Tween.EaseType.Out)
                 .SetTrans(Tween.TransitionType.Quad);
            tween.Finished += () =>
            {
                _bgmPlayer.Stream = stream;
                _bgmPlayer.VolumeDb = 0f;
                _bgmPlayer.Play();
                _bgmNextPlayer.Stop();
                _bgmNextPlayer.VolumeDb = 0f;
            };
        }
        else
        {
            _bgmPlayer.Stream = stream;
            _bgmPlayer.Play();
        }
    }
    
    public void StopBGM(float fadeTime = 1.0f)
    {
        if (!_bgmPlayer.Playing) return;
        
        var tween = CreateTween();
        tween.TweenProperty(_bgmPlayer, "volume_db", -80f, fadeTime);
        tween.Finished += () => _bgmPlayer.Stop();
    }
    
    public void PauseBGM() => _bgmPlayer.StreamPaused = true;
    public void ResumeBGM() => _bgmPlayer.StreamPaused = false;
    
    // ===== SE =====
    
    public void PlaySE(string resourcePath, float pitchScale = 1.0f)
    {
        var stream = LoadStream(resourcePath, _seCache);
        if (stream == null) return;
        
        var player = GetPooledPlayer(_sePool);
        player.Stream = stream;
        player.PitchScale = pitchScale;
        player.Play();
        
        // 播放结束后归还池
        player.Finished += () => _sePool.Enqueue(player);
    }
    
    public void PlaySEAtPosition(string resourcePath, Vector2 position, float pitchScale = 1.0f)
    {
        // 2D 空间音频（需要 AudioStreamPlayer2D）
        var stream = LoadStream(resourcePath, _seCache);
        if (stream == null) return;
        
        var player = new AudioStreamPlayer2D
        {
            Stream = stream,
            PitchScale = pitchScale,
            GlobalPosition = position,
            Bus = "SE"
        };
        AddChild(player);
        player.Play();
        player.Finished += () => player.QueueFree();
    }
    
    // ===== Voice =====
    
    public void PlayVoice(string resourcePath, float pitchScale = 1.0f)
    {
        var stream = LoadStream(resourcePath, _voiceCache);
        if (stream == null) return;
        
        var player = GetPooledPlayer(_voicePool);
        player.Stream = stream;
        player.PitchScale = pitchScale;
        player.Play();
        
        player.Finished += () => _voicePool.Enqueue(player);
    }
    
    public void StopAllVoice()
    {
        foreach (var player in _voicePool)
        {
            if (player.Playing) player.Stop();
        }
    }
    
    // ===== 通用 =====
    
    private AudioStream LoadStream(string path, Dictionary<string, AudioStream> cache)
    {
        if (cache.TryGetValue(path, out var cached)) return cached;
        
        var stream = GD.Load<AudioStream>(path);
        if (stream == null)
        {
            GD.PushError($"[AudioManager] 音频加载失败: {path}");
            return null;
        }
        
        cache[path] = stream;
        return stream;
    }
    
    private AudioStreamPlayer GetPooledPlayer(Queue<AudioStreamPlayer> pool)
    {
        if (pool.Count > 0) return pool.Dequeue();
        
        // 池耗尽时创建临时播放器
        var player = new AudioStreamPlayer { Autoplay = false };
        AddChild(player);
        return player;
    }
    
    public void SetBusVolume(string busName, float volumeLinear)
    {
        int idx = AudioServer.GetBusIndex(busName);
        if (idx >= 0)
            AudioServer.SetBusVolumeDb(idx, Mathf.LinearToDb(volumeLinear));
    }
}