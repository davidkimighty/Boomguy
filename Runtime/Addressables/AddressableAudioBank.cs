using System;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Boomguy
{
    public sealed class AddressableAudioBank : IDisposable
    {
        private readonly AudioPlayer _player;
        private AsyncOperationHandle<AudioBank> _operation;

        public AddressableAudioBank(AudioPlayer player, object key)
        {
            _player = player;
            _operation = Addressables.LoadAssetAsync<AudioBank>(key);
            _operation.Completed += OnCompleted;
        }

        public bool IsDone => _operation.IsValid() && _operation.IsDone;
        public bool IsReady => _operation.IsValid() && _operation.Status == AsyncOperationStatus.Succeeded;
        public AudioBank Bank => IsReady ? _operation.Result : null;

        public void Dispose()
        {
            if (!_operation.IsValid()) return;
            if (_operation.Status == AsyncOperationStatus.Succeeded && !_player.IsDisposed)
                _player.Unload(_operation.Result);
            Addressables.Release(_operation);
            _operation = default;
        }

        private void OnCompleted(AsyncOperationHandle<AudioBank> operation)
        {
            if (operation.Status == AsyncOperationStatus.Succeeded && !_player.IsDisposed)
                _player.Preload(operation.Result);
        }
    }
}
