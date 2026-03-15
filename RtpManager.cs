using System.Collections;
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Encontra uma posição segura em terra para o comando /rtp.
    /// Usa WorldGenerator.GetHeight/GetBiome que funcionam em zonas não carregadas.
    /// </summary>
    public static class RtpManager
    {
        private static bool _searching = false;

        public static void StartSearch(Player player, float minRange, float maxRange)
        {
            if (_searching)
            {
                FeedbackHelper.SendError("Já estamos buscando uma posição segura, espere!");
                return;
            }

            _searching = true;
            FeedbackHelper.Send("Buscando uma posição segura, espere...");
            Plugin.Instance.StartCoroutine(SearchCoroutine(player, minRange, maxRange));
        }

        private static IEnumerator SearchCoroutine(Player player, float minRange, float maxRange)
        {
            int totalAttempts = 0;
            int attemptsPerFrame = 100;
            int maxTotalAttempts = 10000;

            while (totalAttempts < maxTotalAttempts)
            {
                if (player == null)
                {
                    _searching = false;
                    yield break;
                }

                for (int i = 0; i < attemptsPerFrame; i++)
                {
                    totalAttempts++;
                    Vector3 candidate = RandomRingPoint(player.transform.position, minRange, maxRange);

                    if (IsSafePosition(candidate.x, candidate.z, out float groundY))
                    {
                        _searching = false;
                        Vector3 safePos = new Vector3(candidate.x, groundY + 1f, candidate.z);
                        TeleportHelper.Teleport(player, safePos);
                        FeedbackHelper.Send($"Teleportado para uma posição aleatória!");
                        yield break;
                    }
                }

                if (totalAttempts % 2000 == 0)
                {
                    FeedbackHelper.Send($"Ainda buscando... ({totalAttempts} tentativas)");
                }

                yield return null;
            }

            // Falhou após todas as tentativas
            _searching = false;
            FeedbackHelper.SendError("Não foi possível encontrar uma posição segura. Tente novamente!");
        }

        private static Vector3 RandomRingPoint(Vector3 center, float minR, float maxR)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float radius = Random.Range(minR, maxR);
            float x = center.x + Mathf.Cos(angle) * radius;
            float z = center.z + Mathf.Sin(angle) * radius;
            return new Vector3(x, 0f, z);
        }

        /// <summary>
        /// Usa WorldGenerator pra verificar se é terra firme.
        /// WorldGenerator funciona SEM a zona estar carregada — usa a seed do mundo.
        /// </summary>
        private static bool IsSafePosition(float x, float z, out float groundY)
        {
            groundY = 0f;

            // WorldGenerator funciona com terreno não carregado
            if (WorldGenerator.instance == null) return false;

            // GetBiome verifica se não é oceano
            Vector3 pos = new Vector3(x, 0f, z);
            Heightmap.Biome biome = WorldGenerator.instance.GetBiome(pos);

            // Rejeita oceano
            if (biome == Heightmap.Biome.Ocean) return false;

            // GetHeight retorna a altura do terreno na posição
            groundY = WorldGenerator.instance.GetHeight(x, z);

            // Rejeita posições muito baixas (abaixo do nível da água ~30)
            if (groundY < 30f) return false;

            // Rejeita posições fora dos limites do mundo (Valheim world radius ~10500)
            float distFromCenter = Mathf.Sqrt(x * x + z * z);
            if (distFromCenter > 10000f) return false;

            return true;
        }
    }
}
