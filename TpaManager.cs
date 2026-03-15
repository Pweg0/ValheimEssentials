using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Gerencia pedidos de TPA pendentes entre jogadores.
    /// </summary>
    public static class TpaManager
    {
        public struct PendingRequest
        {
            public long RequesterPeerUid;   // ZNetPeer.m_uid for RPC delivery
            public string RequesterName;    // display name for messages
            public long TargetPeerUid;      // ZNetPeer.m_uid for notification
            public string TargetName;       // display name for messages
            public DateTime ExpiresAt;      // DateTime.UtcNow + 60s
        }

        private static readonly Dictionary<long, PendingRequest> _pending = new();

        /// <summary>
        /// Adiciona um pedido pendente. Retorna false se o requerente ja tem um pedido ativo.
        /// </summary>
        public static bool TryAddRequest(long requesterKey, PendingRequest req)
        {
            if (_pending.ContainsKey(requesterKey))
                return false;
            _pending[requesterKey] = req;
            return true;
        }

        /// <summary>
        /// Verifica se o requerente ja tem um pedido pendente.
        /// </summary>
        public static bool HasPendingFromRequester(long requesterKey)
        {
            return _pending.ContainsKey(requesterKey);
        }

        /// <summary>
        /// Consume o pedido onde o alvo e o peer especificado.
        /// Busca linear O(n) — aceitavel para servidores privados de 2-10 jogadores.
        /// </summary>
        public static bool TryConsumeByTarget(long targetPeerUid, out PendingRequest req)
        {
            foreach (var kvp in _pending)
            {
                if (kvp.Value.TargetPeerUid == targetPeerUid)
                {
                    req = kvp.Value;
                    _pending.Remove(kvp.Key);
                    return true;
                }
            }
            req = default;
            return false;
        }

        /// <summary>
        /// Obtem o pedido pendente do requerente sem consumi-lo.
        /// </summary>
        public static bool TryGetPending(long requesterKey, out PendingRequest req)
        {
            return _pending.TryGetValue(requesterKey, out req);
        }

        /// <summary>
        /// Remove o pedido pendente do requerente.
        /// </summary>
        public static void Remove(long requesterKey)
        {
            _pending.Remove(requesterKey);
        }

        /// <summary>
        /// Limpa todos os pedidos pendentes (usar no ZNet.Destroy).
        /// </summary>
        public static void Clear()
        {
            _pending.Clear();
        }

        /// <summary>
        /// Coroutine de expiracao: aguarda delaySeconds e notifica ambas as partes se o pedido ainda estiver ativo.
        /// </summary>
        public static IEnumerator ExpireAfterDelay(long requesterKey, float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);

            if (!_pending.TryGetValue(requesterKey, out PendingRequest req))
                yield break; // already consumed by /tpaccept or removed

            _pending.Remove(requesterKey);

            // Notify requester: "Pedido de TP para <TargetName> expirou"
            ZPackage pkgR = new ZPackage();
            pkgR.Write(req.TargetName);
            ZRoutedRpc.instance.InvokeRoutedRpc(req.RequesterPeerUid, "VE_TpaExpireRequester", pkgR);

            // Notify target: "Pedido de TP de <RequesterName> expirou"
            ZPackage pkgT = new ZPackage();
            pkgT.Write(req.RequesterName);
            ZRoutedRpc.instance.InvokeRoutedRpc(req.TargetPeerUid, "VE_TpaExpireTarget", pkgT);
        }
    }
}
