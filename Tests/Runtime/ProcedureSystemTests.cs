using System;
using System.Collections.Generic;
using GameFramework.Runtime.Procedure;
using NUnit.Framework;
using UnityHFSM;
using UnityHFSM.Exceptions;

namespace GameFramework.Tests
{
    public abstract class LoggingProcedure : ProcedureBase
    {
        public static readonly List<string> Log = new List<string>();
        public override void OnEnter() => Log.Add($"enter {GetType().Name}");
        public override void OnExit() => Log.Add($"exit {GetType().Name}");
    }

    public sealed class LaunchProcedure : ProcedureBase
    {
        public override void OnEnter() => ChangeProcedure<LoadProcedure>();
    }

    public sealed class LoadProcedure : ProcedureBase
    {
        public override void OnEnter() => ChangeProcedure<GameProcedure>();
    }

    public sealed class GameProcedure : LoggingProcedure
    {
    }

    public sealed class MenuProcedure : LoggingProcedure
    {
    }

    public class ProcedureSystemTests
    {
        private ProcedureSystem _procedure;

        [SetUp]
        public void SetUp()
        {
            LoggingProcedure.Log.Clear();
            _procedure = new ProcedureSystem();
        }

        [TearDown]
        public void TearDown() => _procedure.Dispose();

        [Test]
        public void Start_EntersGivenProcedure()
        {
            var menu = new MenuProcedure();
            _procedure.AddProcedure(menu).AddProcedure(new GameProcedure());
            Assert.IsNull(_procedure.CurrentProcedure);

            _procedure.Start(typeof(MenuProcedure));

            Assert.AreSame(menu, _procedure.CurrentProcedure);
            Assert.AreSame(_procedure, menu.Procedure);
            CollectionAssert.AreEqual(new[] { "enter MenuProcedure" }, LoggingProcedure.Log);
        }

        [Test]
        public void ChangeProcedure_InsideOnEnter_ChainsLaunchToLoadToGame()
        {
            _procedure.AddProcedure(new LaunchProcedure()).AddProcedure(new LoadProcedure()).AddProcedure(new GameProcedure());
            _procedure.Start<LaunchProcedure>();

            Assert.IsInstanceOf<GameProcedure>(_procedure.CurrentProcedure);
        }

        [Test]
        public void ChangeProcedure_ExitsOldAndEntersNew()
        {
            _procedure.AddProcedure(new MenuProcedure()).AddProcedure(new GameProcedure());
            _procedure.Start<MenuProcedure>();
            _procedure.ChangeProcedure<GameProcedure>();

            CollectionAssert.AreEqual(
                new[] { "enter MenuProcedure", "exit MenuProcedure", "enter GameProcedure" }, LoggingProcedure.Log);
        }

        [Test]
        public void HfsmTransition_WorksOnProcedures()
        {
            bool loaded = false;
            _procedure.AddProcedure(new MenuProcedure()).AddProcedure(new GameProcedure());
            _procedure.AddTransition(typeof(MenuProcedure), typeof(GameProcedure), _ => loaded);
            _procedure.Start<MenuProcedure>();

            _procedure.OnLogic();
            Assert.IsInstanceOf<MenuProcedure>(_procedure.CurrentProcedure);

            loaded = true;
            _procedure.OnLogic();
            Assert.IsInstanceOf<GameProcedure>(_procedure.CurrentProcedure);
        }

        [Test]
        public void Start_Twice_Throws()
        {
            _procedure.AddProcedure(new MenuProcedure());
            _procedure.Start<MenuProcedure>();
            Assert.Throws<InvalidOperationException>(() => _procedure.Start<MenuProcedure>());
        }

        [Test]
        public void ChangeProcedure_BeforeStart_Throws()
        {
            _procedure.AddProcedure(new MenuProcedure());
            Assert.Throws<InvalidOperationException>(() => _procedure.ChangeProcedure<MenuProcedure>());
        }

        [Test]
        public void ChangeProcedure_ToUnregistered_Throws()
        {
            _procedure.AddProcedure(new MenuProcedure());
            _procedure.Start<MenuProcedure>();
            Assert.Throws<StateMachineException>(() => _procedure.ChangeProcedure<GameProcedure>());
        }

        [Test]
        public void AddProcedure_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _procedure.AddProcedure(null));
        }

        [Test]
        public void Dispose_ExitsCurrentProcedure()
        {
            _procedure.AddProcedure(new MenuProcedure());
            _procedure.Start<MenuProcedure>();
            _procedure.Dispose();

            Assert.IsNull(_procedure.CurrentProcedure);
            Assert.AreEqual("exit MenuProcedure", LoggingProcedure.Log[LoggingProcedure.Log.Count - 1]);
        }
    }
}
