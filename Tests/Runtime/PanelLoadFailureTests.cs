using System;
using GameFramework.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameFramework.Tests
{
    /// <summary>
    /// 界面资源加载失败时的行为：回调拿到 null、不卡在加载中、不多退引用、弹窗队列继续。
    /// </summary>
    public class PanelLoadFailureTests
    {
        private sealed class FailingProvider : IResourceProvider
        {
            public int LoadCount;
            public int UnloadCount;

            public void LoadAssetAsync<T>(IPanelAddress address, Action<T> callback) where T : Object
            {
                LoadCount++;
                callback?.Invoke(null);
            }

            public void UnloadAsset<T>(IPanelAddress address, T asset) where T : Object
            {
                UnloadCount++;
            }
        }

        private sealed class NullResolver : IPanelAddressResolver
        {
            public IPanelAddress Resolve(Type panelType) => null;
        }

        private sealed class PanelA : UIPanelEntity
        {
        }

        private sealed class PanelB : UIPanelEntity
        {
        }

        private GameObject _root;
        private UISystem _ui;
        private FailingProvider _provider;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject(nameof(PanelLoadFailureTests));
            // 保持未激活，跳过 UISystem.Awake 按 Inspector 类型名创建提供者
            _root.SetActive(false);
            _ui = _root.AddComponent<UISystem>();
            _provider = new FailingProvider();
            _ui.Init(_provider, new NullResolver());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void OpenPanel_LoadFails_CallbackGetsNull_AndCanRetry()
        {
            // 失败路径会打 Error 日志，这里验证的是失败之后的行为
            LogAssert.ignoreFailingMessages = true;
            var called = 0;
            UIPanelEntity result = null;
            _ui.OpenPanelAsync<PanelA>(UIGroup.Main, onComplete: panel =>
            {
                called++;
                result = panel;
            });

            Assert.AreEqual(1, called);
            Assert.IsNull(result);
            Assert.IsFalse(_ui.IsPanelOpen<PanelA>());

            // 没有卡在"加载中"：再次打开会重新加载，而不是被当成重复打开忽略
            _ui.OpenPanelAsync<PanelA>(UIGroup.Main, onComplete: _ => called++);
            Assert.AreEqual(2, _provider.LoadCount);
            Assert.AreEqual(2, called);
        }

        [Test]
        public void PreloadPanel_LoadFails_CompletesWithoutUnload_AndOpenReloads()
        {
            // 失败路径会打 Error 日志，这里验证的是失败之后的行为
            LogAssert.ignoreFailingMessages = true;
            var completed = false;
            _ui.PreloadPanel<PanelA>(() => completed = true);

            Assert.IsTrue(completed, "预加载失败也要回调，否则 await 会一直挂着");
            Assert.AreEqual(0, _provider.UnloadCount, "失败没有拿到引用，不能 Unload");

            // 预加载记录已撤掉：可以再预加载，打开也会重新加载
            Assert.DoesNotThrow(() => _ui.PreloadPanel<PanelA>());
            _ui.OpenPanelAsync<PanelA>(UIGroup.Main);
            Assert.AreEqual(3, _provider.LoadCount);
        }

        [Test]
        public void Popup_LoadFails_QueueMovesOn_AndStops()
        {
            // 失败路径会打 Error 日志，这里验证的是失败之后的行为
            LogAssert.ignoreFailingMessages = true;
            _ui.AddPopUpPanel<PanelA>(2u, UIGroup.PopUp, isPreload: false);
            _ui.AddPopUpPanel<PanelB>(1u, UIGroup.PopUp, isPreload: false);

            _ui.StartPopupPanel();

            Assert.AreEqual(2, _provider.LoadCount, "第一个弹窗失败后应接着弹第二个");
            Assert.IsFalse(_ui.IsPopuping, "队列弹完后应结束，而不是一直停在失败的弹窗上");
        }
    }
}
