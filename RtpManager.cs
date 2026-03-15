using System.Collections;
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Encontra uma posição segura em terra para o comando /rtp.
    /// Usa coroutine para buscar sem travar o jogo.
    /// </summary>
    public static class RtpManager
    {
        private static bool _searching = false;

        /// <summary>
        /// Inicia a busca por uma posição segura. Usa coroutine para não travar.
        /// Envia mensagem ao jogador e teleporta quando encontrar.
        /// </summary>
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

        /// <summary>
        /// Coroutine que busca posição segura em lotes de 50 tentativas por frame.
        /// Continua até encontrar (sem limite).
        /// </summary>
        private static IEnumerator SearchCoroutine(Player player, float minRange, float maxRange)
        {
            int totalAttempts = 0;
            int attemptsPerFrame = 50;

            while (true)
            {
                if (player == null || ZoneSystem.instance == null)
                {
                    _searching = false;
                    FeedbackHelper.SendError("Busca cancelada.");
                    yield break;
                }

                for (int i = 0; i < attemptsPerFrame; i++)
                {
                    totalAttempts++;
                    Vector3 candidate = RandomRingPoint(player.transform.position, minRange, maxRange);

                    if (IsSafeLandPosition(candidate.x, candidate.z, out float groundY))
                    {
                        _searching = false;
                        // Usa groundY direto — sem offset alto pra evitar queda
                        Vector3 safePos = new Vector3(candidate.x, groundY + 0.5f, candidate.z);
                        TeleportHelper.Teleport(player, safePos);
                        FeedbackHelper.Send($"Teleportado para uma posição aleatória! ({totalAttempts} tentativas)");
                        yield break;
                    }
                }

                // Aviso a cada 500 tentativas
                if (totalAttempts % 500 == 0)
                {
                    FeedbackHelper.Send($"Ainda buscando... ({totalAttempts} tentativas)");
                }

                // Espera um frame pra não travar o jogo
                yield return null;
            }
        }

        /// <summary>
        /// Gera um ponto aleatório em anel ao redor do jogador (não da origem).
        /// </summary>
        private static Vector3 RandomRingPoint(Vector3 center, float minR, float maxR)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float radius = Random.Range(minR, maxR);
            float x = center.x + Mathf.Cos(angle) * radius;
            float z = center.z + Mathf.Sin(angle) * radius;
            return new Vector3(x, 0f, z);
        }

        /// <summary>
        /// Verifica se a posição (x, z) é terra sólida acima do nível da água.
        /// Usa GetGroundHeight (ignora árvores e objetos) pra evitar cair de cima de árvore.
        /// groundY >= 30f = acima do oceano.
        /// </summary>
        private static bool IsSafeLandPosition(float x, float z, out float groundY)
        {
            groundY = 0f;
            Vector3 pos = new Vector3(x, 500f, z);

            // GetGroundHeight retorna a altura do TERRENO, ignorando objetos como árvores
            if (ZoneSystem.instance.GetGroundHeight(pos, out groundY))
            {
                // Acima do oceano (water level ~30) e dentro dos limites do mundo
                return groundY >= 30f;
            }

            // Fallback: tenta GetSolidHeight
            if (ZoneSystem.instance.GetSolidHeight(pos, out groundY))
            {
                return groundY >= 30f;
            }

            return false;
        }
    }
}
