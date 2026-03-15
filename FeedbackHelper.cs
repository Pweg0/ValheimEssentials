using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Envia mensagens formatadas no chat local do jogador.
    /// Todas as mensagens do mod passam por aqui.
    /// </summary>
    public static class FeedbackHelper
    {
        private const string Prefix = "<color=orange>[Essentials]</color>";

        /// <summary>
        /// Envia uma mensagem com o prefixo [Essentials] no chat local.
        /// </summary>
        public static void Send(string message)
        {
            if (Chat.instance == null) return;
            Chat.instance.AddString($"{Prefix} {message}");
        }

        /// <summary>
        /// Envia uma mensagem de erro com o prefixo [Essentials] no chat local.
        /// </summary>
        public static void SendError(string message)
        {
            if (Chat.instance == null) return;
            Chat.instance.AddString($"{Prefix} <color=red>{message}</color>");
        }
    }
}
