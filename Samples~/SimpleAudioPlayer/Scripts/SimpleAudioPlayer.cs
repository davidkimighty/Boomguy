using Boomguy;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

public class SimpleAudioPlayer : MonoBehaviour
{
    private const string PauseLabel = "Pause";
    private const string ResumeLabel = "Resume";

    [SerializeField] private AudioMixer _mixer;
    [SerializeField] private string _volumeParameter = "MasterVolume";
    [SerializeField] private int _maxVoices = 32;
    [SerializeField] private Transform _listener;
    [SerializeField] private AudioPreset[] _keyboardClicks;
    [SerializeField] private AudioPreset _positionalClick;
    [SerializeField] private Transform _orbiter;
    [SerializeField] private float _orbitRadius = 3.5f;
    [SerializeField] private float _orbitDegreesPerSecond = 90f;
    [SerializeField] private float _orbitClickInterval = 0.4f;
    [SerializeField] private float _randomRadius = 4f;
    [SerializeField] private float _stopFadeDuration = 0.5f;
    [SerializeField] private Button _clickButton;
    [SerializeField] private Button _randomButton;
    [SerializeField] private Button _orbitButton;
    [SerializeField] private Button _pauseButton;
    [SerializeField] private Button _stopButton;
    [SerializeField] private Text _pauseButtonLabel;
    [SerializeField] private Slider _volumeSlider;

    private AudioPlayer _player;
    private bool _orbiting;
    private bool _paused;
    private float _orbitAngle;
    private float _nextOrbitClick;

    private void Awake()
    {
        _player = new AudioPlayer(_mixer, _maxVoices);
        _player.SetListener(_listener);
        _clickButton.onClick.AddListener(PlayClick);
        _randomButton.onClick.AddListener(PlayAtRandomPosition);
        _orbitButton.onClick.AddListener(ToggleOrbit);
        _pauseButton.onClick.AddListener(TogglePause);
        _stopButton.onClick.AddListener(StopAll);
        _volumeSlider.onValueChanged.AddListener(SetVolume);
        _orbiter.gameObject.SetActive(false);
    }

    private void Start()
    {
        SetVolume(_volumeSlider.value);
    }

    private void Update()
    {
        if (!_orbiting || _paused) return;
        _orbitAngle += _orbitDegreesPerSecond * Time.deltaTime;
        _orbiter.position = transform.position + Quaternion.AngleAxis(_orbitAngle, Vector3.forward) * Vector3.right * _orbitRadius;
        if (Time.time < _nextOrbitClick) return;
        _nextOrbitClick = Time.time + _orbitClickInterval;
        _player.Play(_positionalClick, _orbiter);
    }

    private void OnDestroy()
    {
        _player.Dispose();
    }

    private void PlayClick()
    {
        _player.Play(_keyboardClicks[Random.Range(0, _keyboardClicks.Length)]);
    }

    private void PlayAtRandomPosition()
    {
        _player.Play(_positionalClick, transform.position + (Vector3)(Random.insideUnitCircle * _randomRadius));
    }

    private void ToggleOrbit()
    {
        _orbiting = !_orbiting;
        _orbiter.gameObject.SetActive(_orbiting);
    }

    private void TogglePause()
    {
        _paused = !_paused;
        if (_paused)
            _player.PauseAll();
        else
            _player.ResumeAll();
        _pauseButtonLabel.text = _paused ? ResumeLabel : PauseLabel;
    }

    private void StopAll()
    {
        _player.StopAll(_stopFadeDuration);
    }

    private void SetVolume(float value01)
    {
        _player.SetVolume(_volumeParameter, value01);
    }
}
