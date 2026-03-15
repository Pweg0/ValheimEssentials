using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Encontra uma posição segura em terra para o comando /rtp.
    /// Rejeita posições oceânicas via checagem de nível d'água (groundY < 30f).
    /// </summary>
    public static class RtpManager
    {
        /// <summary>
        /// Busca uma posição aleatória segura em terra dentro do anel definido por minRange e maxRange.
        /// Retorna null se não encontrar posição válida após maxAttempts tentativas.
        /// </summary>
        public static Vector3? FindSafePosition(float minRange, float maxRange, int maxAttempts = 30)
        {
            if (ZoneSystem.instance == null) return null;

            for (int i = 0; i < maxAttempts; i++)
            {
                Vector3 candidate = RandomRingPoint(minRange, maxRange);
                if (IsSafeLandPosition(candidate.x, candidate.z, out float groundY))
                {
                    return new Vector3(candidate.x, groundY + 2f, candidate.z);
                }
            }

            return null;
        }

        /// <summary>
        /// Gera um ponto aleatório em anel entre minR e maxR ao redor da origem (0,0).
        /// </summary>
        private static Vector3 RandomRingPoint(float minR, float maxR)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float radius = Random.Range(minR, maxR);
            float x = Mathf.Cos(angle) * radius;
            float z = Mathf.Sin(angle) * radius;
            return new Vector3(x, 0f, z);
        }

        /// <summary>
        /// Verifica se a posição (x, z) é terra sólida acima do nível da água.
        /// Retorna true apenas se GetSolidHeight suceder e groundY >= 30f.
        /// </summary>
        private static bool IsSafeLandPosition(float x, float z, out float groundY)
        {
            groundY = 0f;
            if (!ZoneSystem.instance.GetSolidHeight(new Vector3(x, 0f, z), out groundY))
                return false;

            if (groundY < 30f)
                return false;

            return true;
        }
    }
}
