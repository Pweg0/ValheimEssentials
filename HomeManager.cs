using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Gerencia homes dos jogadores com persistência em arquivo JSON simples.
    /// Cada mundo tem seu próprio arquivo de homes.
    /// </summary>
    public static class HomeManager
    {
        private static readonly Dictionary<string, Dictionary<string, Vector3>> PlayerHomes = new();
        private static string _currentFile;
        private static bool _loaded = false;

        private static string GetSavePath()
        {
            string worldName = "default";
            try
            {
                if (ZNet.instance != null)
                {
                    string name = ZNet.instance.GetWorldName();
                    if (!string.IsNullOrEmpty(name) && name != "")
                        worldName = name;
                }
            }
            catch
            {
                // GetWorldName pode falhar durante Awake — usa default
            }
            string dir = Path.Combine(BepInEx.Paths.ConfigPath, "ValheimEssentials");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, $"homes_{worldName}.txt");
        }

        /// <summary>
        /// Garante que os homes foram carregados. Chamado automaticamente antes de qualquer operacao.
        /// </summary>
        private static void EnsureLoaded()
        {
            if (_loaded) return;
            Load();
        }

        /// <summary>
        /// Reseta o flag de carregamento para forçar reload na próxima operação.
        /// Chamado quando o jogador entra em um mundo (ZNet.Awake).
        /// </summary>
        public static void Reset()
        {
            _loaded = false;
            PlayerHomes.Clear();
        }

        public static void Load()
        {
            PlayerHomes.Clear();
            _currentFile = GetSavePath();
            _loaded = true;
            Plugin.Log.LogInfo($"[ValheimEssentials] Tentando carregar homes de: {_currentFile}");

            if (!File.Exists(_currentFile))
            {
                Plugin.Log.LogInfo($"[ValheimEssentials] Arquivo de homes nao encontrado: {_currentFile}");
                return;
            }

            foreach (string line in File.ReadAllLines(_currentFile))
            {
                // Formato: playerId|homeName|x|y|z
                string[] parts = line.Split('|');
                if (parts.Length != 5) continue;

                string playerId = parts[0];
                string homeName = parts[1];
                if (float.TryParse(parts[2], out float x) &&
                    float.TryParse(parts[3], out float y) &&
                    float.TryParse(parts[4], out float z))
                {
                    if (!PlayerHomes.ContainsKey(playerId))
                        PlayerHomes[playerId] = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);

                    PlayerHomes[playerId][homeName] = new Vector3(x, y, z);
                }
            }

            Plugin.Log.LogInfo($"Homes carregadas de {_currentFile}: {PlayerHomes.Values.Sum(h => h.Count)} total");
        }

        public static void Save()
        {
            _currentFile = GetSavePath();
            var lines = new List<string>();

            foreach (var kvp in PlayerHomes)
            {
                string playerId = kvp.Key;
                foreach (var home in kvp.Value)
                {
                    Vector3 pos = home.Value;
                    lines.Add($"{playerId}|{home.Key}|{pos.x}|{pos.y}|{pos.z}");
                }
            }

            string tempFile = _currentFile + ".tmp";
            File.WriteAllLines(tempFile, lines);
            if (File.Exists(_currentFile))
                File.Replace(tempFile, _currentFile, null);
            else
                File.Move(tempFile, _currentFile);
        }

        public static string GetPlayerId(Player player)
        {
            return player.GetPlayerID().ToString();
        }

        public static bool SetHome(Player player, string homeName, Vector3 position)
        {
            EnsureLoaded();
            string id = GetPlayerId(player);
            if (!PlayerHomes.ContainsKey(id))
                PlayerHomes[id] = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);

            var homes = PlayerHomes[id];

            // Se já existe, atualiza
            if (homes.ContainsKey(homeName))
            {
                homes[homeName] = position;
                Save();
                return true;
            }

            // Verifica limite
            if (homes.Count >= Plugin.MaxHomes.Value)
                return false;

            homes[homeName] = position;
            Save();
            return true;
        }

        public static bool RemoveHome(Player player, string homeName)
        {
            EnsureLoaded();
            string id = GetPlayerId(player);
            if (!PlayerHomes.ContainsKey(id))
                return false;

            bool removed = PlayerHomes[id].Remove(homeName);
            if (removed) Save();
            return removed;
        }

        public static Vector3? GetHome(Player player, string homeName)
        {
            EnsureLoaded();
            string id = GetPlayerId(player);
            if (!PlayerHomes.ContainsKey(id))
                return null;

            if (PlayerHomes[id].TryGetValue(homeName, out Vector3 pos))
                return pos;

            return null;
        }

        public static List<string> GetHomeNames(Player player)
        {
            EnsureLoaded();
            string id = GetPlayerId(player);
            if (!PlayerHomes.ContainsKey(id))
                return new List<string>();

            return PlayerHomes[id].Keys.ToList();
        }
    }
}
