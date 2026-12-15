#if DORIES_YOOASSET_SUPPORT
using System;
using System.Collections.Generic;
using Dories.YooassetSystem.Runtime.AssetLoader;
using Object = UnityEngine.Object;

namespace GameFramework.Runtime.UI.External.DoriesYooAsset
{
    public class DoriesResourceProvider : IResourceProvider
    {
        private AssetLoaderEntity _assetLoaderEntity;

        // 每个地址持有的引用：一次成功加载压入一个，UnloadAsset 弹出一个释放
        private readonly Dictionary<string, Stack<IDisposable>> _refs = new();

        public DoriesResourceProvider()
        {
            _assetLoaderEntity = Object.FindObjectOfType<AssetLoaderEntity>();
            if (_assetLoaderEntity == null)
            {
                throw new InvalidOperationException("AssetLoaderEntity not found");
            }
        }

        public void LoadAssetAsync<T>(IPanelAddress address, Action<T> callback) where T : Object
        {
            var doriesAddress = address as DoriesPanelAddress;

            _assetLoaderEntity.LoadAssetAsync<T>(doriesAddress.packageName, doriesAddress.assetPath, assetRef =>
            {
                if (assetRef != null)
                {
                    var key = RefKey(doriesAddress);
                    if (!_refs.TryGetValue(key, out var stack))
                        _refs[key] = stack = new Stack<IDisposable>();
                    stack.Push(assetRef);
                }
                callback?.Invoke(assetRef?.Asset);
            }, doriesAddress.priority);
        }

        public void UnloadAsset<T>(IPanelAddress address, T asset) where T : Object
        {
            var key = RefKey(address as DoriesPanelAddress);
            if (!_refs.TryGetValue(key, out var stack))
                return;

            stack.Pop().Dispose();
            if (stack.Count == 0)
                _refs.Remove(key);
        }

        private string RefKey(DoriesPanelAddress address) => address.packageName + "|" + address.assetPath;
    }
}
#endif