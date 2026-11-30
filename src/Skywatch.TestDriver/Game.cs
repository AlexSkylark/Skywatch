using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>Creating, saving, loading and moving between scenes, the way the stock menus do it.</summary>
    internal static class KspGame
    {
        private const string SavePrefix = "autotest-";
        private const float SettleSeconds = 4f;

        private static int _scenesReady;
        private static Listener _listener;

        // KSP events take instance methods only: they read the delegate target when subscribing.
        private sealed class Listener
        {
            public void OnSceneReady(GameScenes scene) => _scenesReady++;
        }

        private static void Listen()
        {
            if (_listener != null) return;
            _listener = new Listener();
            GameEvents.onLevelWasLoadedGUIReady.Add(_listener.OnSceneReady);
        }

        private static string PathOf(string folder, string file)
        {
            // Every file access goes through here: nothing outside the autotest saves is ever written.
            if (!folder.StartsWith(SavePrefix, StringComparison.Ordinal))
                throw new InvalidOperationException("Not an autotest save: " + folder);
            return Path.Combine(KSPUtil.ApplicationRootPath, "saves/" + folder + "/" + file + ".sfs");
        }

        public static IEnumerator NewGame(string folder, Game.Modes mode)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathOf(folder, "persistent")));
            HighLogic.SaveFolder = folder;
            var parameters = GameParameters.GetDefaultParameters(mode, GameParameters.Preset.Normal);
            var game = GamePersistence.CreateNewGame(folder, mode, parameters, "Squad/Flags/default",
                GameScenes.SPACECENTER, EditorFacility.VAB);
            HighLogic.CurrentGame = game;
            GamePersistence.UpdateScenarioModules(game);
            GameEvents.onGameNewStart.Fire();
            yield return Await(GameScenes.SPACECENTER, game.Start);
            yield return RewriteSave(DismissIntroPopups);
        }

        public static void Save(string file = "persistent")
        {
            PathOf(HighLogic.SaveFolder, file);
            GamePersistence.SaveGame(file, HighLogic.SaveFolder, SaveMode.OVERWRITE);
        }

        /// <summary>The same sequence the main menu's load dialog runs.</summary>
        public static IEnumerator Load(string folder, string file = "persistent")
        {
            PathOf(folder, file);
            var node = GamePersistence.LoadSFSFile(file, folder);
            var game = node != null ? GamePersistence.LoadGameCfg(node, folder, true, false) : null;
            if (game == null) throw new InvalidOperationException($"Could not load {folder}/{file}");
            HighLogic.CurrentGame = game;
            HighLogic.SaveFolder = folder;
            GamePersistence.UpdateScenarioModules(game);
            GamePersistence.SaveGame(game, "persistent", folder, SaveMode.OVERWRITE);
            GameEvents.onGameStatePostLoad.Fire(node);
            yield return Await(GameScenes.SPACECENTER, game.Start);
        }

        /// <summary>Saves, as leaving a scene does in stock, and loads another scene.</summary>
        public static IEnumerator GoTo(GameScenes scene)
        {
            Save();
            Action load;
            if (scene == GameScenes.EDITOR) load = () => EditorDriver.StartEditor(EditorFacility.VAB);
            else load = () => HighLogic.LoadScene(scene);
            yield return Await(scene, load);
        }

        private static IEnumerator Await(GameScenes scene, Action load)
        {
            Listen();
            var before = _scenesReady;
            load();
            while (_scenesReady == before || HighLogic.LoadedScene != scene) yield return null;
            yield return new WaitForSecondsRealtime(SettleSeconds);
        }

        /// <summary>Launches a stock craft (uncrewed) on the launch pad, as the launch site does.</summary>
        public static IEnumerator Launch(string craftFile)
        {
            PathOf(HighLogic.SaveFolder, "persistent");
            var path = Path.Combine(KSPUtil.ApplicationRootPath, craftFile);
            var craft = ConfigNode.Load(path);
            if (craft == null) throw new InvalidOperationException("Craft not found: " + craftFile);
            var manifest = VesselCrewManifest.FromConfigNode(craft);
            yield return Await(GameScenes.FLIGHT, () => FlightDriver.StartWithNewLaunch(path,
                HighLogic.CurrentGame.flagURL, "LaunchPad", manifest));
        }

        private static void DismissIntroPopups(ConfigNode game)
        {
            var intro = Scenario(game, "ScenarioNewGameIntro");
            if (intro == null) return;
            foreach (var flag in new[] { "kscComplete", "editorComplete", "tsComplete" }) intro.SetValue(flag, "True", true);
        }

        private static ConfigNode Scenario(ConfigNode game, string name)
        {
            foreach (var node in game.GetNodes("SCENARIO"))
            {
                if (node.GetValue("name") == name) return node;
            }
            return null;
        }

        /// <summary>Saves the current autotest game, edits the GAME node of persistent.sfs and loads it again.</summary>
        private static IEnumerator RewriteSave(Action<ConfigNode> edit)
        {
            var folder = HighLogic.SaveFolder;
            Save();
            var path = PathOf(folder, "persistent");
            var root = ConfigNode.Load(path);
            edit(root.GetNode("GAME"));
            root.Save(path);
            yield return Load(folder);
        }

        /// <summary>Edits the saved Skywatch data (the SkywatchScenario node) and reloads the game.</summary>
        public static IEnumerator RewriteSkywatchData(Action<ConfigNode> edit) => RewriteSave(game =>
        {
            var scenario = Scenario(game, "SkywatchScenario");
            if (scenario == null) throw new InvalidOperationException("The save has no Skywatch data.");
            edit(scenario);
        });

        /// <summary>Edits one saved scenario of the current autotest game and reloads it.</summary>
        public static IEnumerator RewriteScenario(string name, Action<ConfigNode> edit) => RewriteSave(game =>
        {
            var scenario = Scenario(game, name);
            if (scenario == null) throw new InvalidOperationException("The save has no " + name + ".");
            edit(scenario);
        });

        /// <summary>Makes the current autotest game look like one made without Skywatch, and reloads it.</summary>
        public static IEnumerator RemoveSkywatchData() => RewriteSave(game =>
        {
            var scenario = Scenario(game, "SkywatchScenario");
            if (scenario != null) game.RemoveNode(scenario);
        });

        public static IEnumerator SetGameSeed(ulong seed) => RewriteSkywatchData(scenario =>
            scenario.GetNode("OBSERVATORY").SetValue("gameSeed", seed.ToString(CultureInfo.InvariantCulture), true));
    }
}
