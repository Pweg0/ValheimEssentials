using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Registra e implementa os canais ZRoutedRpc para o sistema de TPA.
    /// </summary>
    public static class RpcChannels
    {
        // VE_TpaNotify type byte constants
        // 0 = error message (show via SendError — name field contains full error text)
        // 1 = request sent confirmation ("Pedido de TP enviado para <name>!")
        // 2 = incoming request ("<name> quer se teleportar para voce! Use /tpaccept")
        // 3 = accept confirmation to target ("<name> foi teleportado para voce!")

        /// <summary>
        /// Registra os 6 canais ZRoutedRpc de TPA. Deve ser chamado no ZNet_Start_Patch.Postfix().
        /// </summary>
        public static void Register()
        {
            ZRoutedRpc.instance.Register<ZPackage>("VE_TpaRequest",         RPC_Server_TpaRequest);
            ZRoutedRpc.instance.Register<ZPackage>("VE_TpaNotify",          RPC_Client_TpaNotify);
            ZRoutedRpc.instance.Register<ZPackage>("VE_TpaAccept",          RPC_Server_TpaAccept);
            ZRoutedRpc.instance.Register<ZPackage>("VE_TpaExecute",         RPC_Client_TpaExecute);
            ZRoutedRpc.instance.Register<ZPackage>("VE_TpaExpireRequester", RPC_Client_TpaExpireRequester);
            ZRoutedRpc.instance.Register<ZPackage>("VE_TpaExpireTarget",    RPC_Client_TpaExpireTarget);
            Plugin.Log.LogInfo("[ValheimEssentials] RPCs de TPA registrados.");
        }

        // -------------------------------------------------------------------------
        // Client-side send helpers (called from CommandRouter)
        // -------------------------------------------------------------------------

        /// <summary>
        /// Envia pedido de TPA ao servidor. Chamado pelo CommandRouter no cliente.
        /// Payload: requesterName (string), targetQuery (string)
        /// </summary>
        public static void SendTpaRequest(Player player, string targetQuery)
        {
            ZPackage pkg = new ZPackage();
            pkg.Write(player.GetPlayerName());  // requesterName
            pkg.Write(targetQuery);             // targetNameQuery
            long serverPeerUid = GetServerPeerUid();
            ZRoutedRpc.instance.InvokeRoutedRPC(serverPeerUid, "VE_TpaRequest", pkg);
        }

        /// <summary>
        /// Envia aceite de TPA ao servidor. Chamado pelo CommandRouter no cliente.
        /// Payload: (empty)
        /// </summary>
        public static void SendTpaAccept()
        {
            ZPackage pkg = new ZPackage();
            long serverPeerUid = GetServerPeerUid();
            ZRoutedRpc.instance.InvokeRoutedRPC(serverPeerUid, "VE_TpaAccept", pkg);
        }

        /// <summary>
        /// Retorna o UID do server peer. Em dedicated server usa GetServerPeer().
        /// Em P2P (host), o servidor e o proprio jogador, entao usa m_uid do proprio ZNet.
        /// </summary>
        private static long GetServerPeerUid()
        {
            if (ZNet.instance.IsServer())
            {
                // Somos o host — enviamos o RPC para nos mesmos
                return ZNet.instance.GetUID();
            }

            ZNetPeer serverPeer = ZNet.instance.GetServerPeer();
            if (serverPeer != null)
                return serverPeer.m_uid;

            // Fallback: tenta enviar para todos (ultimo recurso)
            Plugin.Log.LogWarning("[ValheimEssentials] GetServerPeerUid: server peer nao encontrado, usando GetUID()");
            return ZNet.instance.GetUID();
        }

        // -------------------------------------------------------------------------
        // Server-side RPC handlers
        // -------------------------------------------------------------------------

        /// <summary>
        /// Servidor recebe pedido de TPA do cliente.
        /// Payload lido: requesterName (string), targetQuery (string)
        /// </summary>
        private static void RPC_Server_TpaRequest(long sender, ZPackage pkg)
        {
            string requesterName = pkg.ReadString();
            string targetQuery   = pkg.ReadString();

            // Find target peer by partial case-insensitive name match
            var matches = FindByNameQuery(targetQuery);

            if (matches.Count == 0)
            {
                SendNotifyError(sender, "Jogador nao encontrado ou offline");
                return;
            }

            if (matches.Count > 1)
            {
                string names = string.Join(", ", matches.Select(p => p.PlayerName));
                SendNotifyError(sender, $"Multiplos jogadores encontrados: {names}. Seja mais especifico!");
                return;
            }

            PlayerMatch target = matches[0];

            // Self-TPA guard (server-side belt-and-suspenders)
            if (target.PeerUid == sender)
            {
                SendNotifyError(sender, "Voce nao pode se teleportar para si mesmo!");
                return;
            }

            // Duplicate pending request guard
            if (TpaManager.HasPendingFromRequester(sender))
            {
                SendNotifyError(sender, "Voce ja tem um pedido pendente!");
                return;
            }

            // Build and store pending request
            var req = new TpaManager.PendingRequest
            {
                RequesterPeerUid = sender,
                RequesterName    = requesterName,
                TargetPeerUid    = target.PeerUid,
                TargetName       = target.PlayerName,
                ExpiresAt        = DateTime.UtcNow.AddSeconds(60)
            };

            TpaManager.TryAddRequest(sender, req);

            // Notify target (type 2: incoming request)
            ZPackage notifyTarget = new ZPackage();
            notifyTarget.Write((byte)2);
            notifyTarget.Write(requesterName);
            ZRoutedRpc.instance.InvokeRoutedRPC(target.PeerUid, "VE_TpaNotify", notifyTarget);

            // Confirm to requester (type 1: request sent)
            ZPackage notifyRequester = new ZPackage();
            notifyRequester.Write((byte)1);
            notifyRequester.Write(target.PlayerName);
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, "VE_TpaNotify", notifyRequester);

            // Start expiry coroutine (60s)
            Plugin.Instance.StartCoroutine(TpaManager.ExpireAfterDelay(sender, 60f));
        }

        /// <summary>
        /// Servidor recebe aceite de TPA do cliente (o alvo aceita).
        /// Payload lido: (empty)
        /// </summary>
        private static void RPC_Server_TpaAccept(long sender, ZPackage pkg)
        {
            // sender is the target peer UID (the one who typed /tpaccept)
            if (!TpaManager.TryConsumeByTarget(sender, out TpaManager.PendingRequest req))
            {
                SendNotifyError(sender, "Nenhum pedido de TP pendente para voce!");
                return;
            }

            // Verify requester is still connected
            ZNetPeer requesterPeer = ZNet.instance.GetPeer(req.RequesterPeerUid);
            if (requesterPeer == null)
            {
                SendNotifyError(sender, "O jogador que fez o pedido se desconectou.");
                return;
            }

            // Read target position from ZDO (never trust client-provided position)
            ZNetPeer targetPeer = ZNet.instance.GetPeer(sender);
            if (targetPeer == null)
            {
                SendNotifyError(req.RequesterPeerUid, "Erro ao obter posicao. Tente novamente.");
                return;
            }

            ZDO targetZdo = ZDOMan.instance.GetZDO(targetPeer.m_characterID);
            if (targetZdo == null)
            {
                SendNotifyError(req.RequesterPeerUid, "Erro ao obter posicao. Tente novamente.");
                return;
            }

            Vector3 targetPos = targetZdo.GetPosition();

            // Send VE_TpaExecute to requester
            ZPackage execPkg = new ZPackage();
            execPkg.Write(targetPos);
            execPkg.Write(req.TargetName);
            ZRoutedRpc.instance.InvokeRoutedRPC(req.RequesterPeerUid, "VE_TpaExecute", execPkg);

            // Notify target (type 3: requester was teleported)
            ZPackage notifyTarget = new ZPackage();
            notifyTarget.Write((byte)3);
            notifyTarget.Write(req.RequesterName);
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, "VE_TpaNotify", notifyTarget);
        }

        // -------------------------------------------------------------------------
        // Client-side RPC handlers
        // -------------------------------------------------------------------------

        /// <summary>
        /// Cliente recebe notificacao de TPA do servidor.
        /// Payload lido: type (byte), name (string)
        /// </summary>
        private static void RPC_Client_TpaNotify(long sender, ZPackage pkg)
        {
            byte type = pkg.ReadByte();
            string name = pkg.ReadString();

            switch (type)
            {
                case 0:
                    FeedbackHelper.SendError(name);
                    break;
                case 1:
                    FeedbackHelper.Send($"Pedido de TP enviado para <color=yellow>{name}</color>!");
                    break;
                case 2:
                    FeedbackHelper.Send($"<color=yellow>{name}</color> quer se teleportar para voce! Use /tpaccept");
                    break;
                case 3:
                    FeedbackHelper.Send($"<color=yellow>{name}</color> foi teleportado para voce!");
                    break;
                default:
                    Plugin.Log.LogWarning($"[ValheimEssentials] VE_TpaNotify: tipo desconhecido {type}");
                    break;
            }
        }

        /// <summary>
        /// Cliente executa o teleporte apos /tpaccept do alvo.
        /// Payload lido: targetPos (Vector3), targetName (string)
        /// </summary>
        private static void RPC_Client_TpaExecute(long sender, ZPackage pkg)
        {
            Vector3 targetPos = pkg.ReadVector3();
            string targetName = pkg.ReadString();

            Player player = Player.m_localPlayer;
            if (player == null) return;

            TeleportHelper.Teleport(player, targetPos);
            FeedbackHelper.Send($"Teleportado para <color=yellow>{targetName}</color>!");
        }

        /// <summary>
        /// Cliente (requerente) e notificado que seu pedido expirou.
        /// Payload lido: targetName (string)
        /// </summary>
        private static void RPC_Client_TpaExpireRequester(long sender, ZPackage pkg)
        {
            string targetName = pkg.ReadString();
            FeedbackHelper.Send($"Pedido de TP para <color=yellow>{targetName}</color> expirou");
        }

        /// <summary>
        /// Cliente (alvo) e notificado que o pedido contra ele expirou.
        /// Payload lido: requesterName (string)
        /// </summary>
        private static void RPC_Client_TpaExpireTarget(long sender, ZPackage pkg)
        {
            string requesterName = pkg.ReadString();
            FeedbackHelper.Send($"Pedido de TP de <color=yellow>{requesterName}</color> expirou");
        }

        // -------------------------------------------------------------------------
        // Private helpers
        // -------------------------------------------------------------------------

        /// <summary>
        /// Busca peers conectados cujo nome contenha a query (case-insensitive, partial match).
        /// Em P2P, o host nao aparece em GetPeers(), entao verificamos separadamente.
        /// Retorna lista de (peerUid, playerName) para funcionar tanto com peers quanto com o host.
        /// </summary>
        private static List<PlayerMatch> FindByNameQuery(string query)
        {
            string q = query.ToLowerInvariant();
            var results = new List<PlayerMatch>();

            // Busca em peers remotos (funciona em dedicated e P2P)
            var peers = ZNet.instance.GetPeers();
            foreach (var p in peers)
            {
                if (p.m_playerName != null && p.m_playerName.ToLowerInvariant().Contains(q))
                    results.Add(new PlayerMatch { PeerUid = p.m_uid, PlayerName = p.m_playerName });
            }

            // Em P2P, o host nao esta em GetPeers() — verifica separadamente
            if (ZNet.instance.IsServer() && Player.m_localPlayer != null)
            {
                string hostName = Player.m_localPlayer.GetPlayerName();
                if (hostName != null && hostName.ToLowerInvariant().Contains(q))
                    results.Add(new PlayerMatch { PeerUid = ZNet.instance.GetUID(), PlayerName = hostName });
            }

            return results;
        }

        /// <summary>
        /// Resultado de busca de jogador — funciona tanto pra peers quanto pro host.
        /// </summary>
        public struct PlayerMatch
        {
            public long PeerUid;
            public string PlayerName;
        }

        /// <summary>
        /// Envia uma mensagem de erro via VE_TpaNotify (type 0) para um peer.
        /// </summary>
        private static void SendNotifyError(long peerUid, string errorMessage)
        {
            ZPackage pkg = new ZPackage();
            pkg.Write((byte)0);
            pkg.Write(errorMessage);
            ZRoutedRpc.instance.InvokeRoutedRPC(peerUid, "VE_TpaNotify", pkg);
        }
    }
}
