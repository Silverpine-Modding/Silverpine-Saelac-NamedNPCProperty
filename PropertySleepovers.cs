using System;
using System.Linq;

namespace NamedNPCProperty;

internal static class PropertySleepovers
{
    internal const int InvitationHours = 24;

    // NPCFunction_OfferBed emits this confirmation before its native bed loop.
    // Observe that existing signal without patching/replacing the NPC function or
    // inferring permission from conversation text or a proposed function call.
    internal static int OnNativeNotification(string text)
    {
        if (!Plugin.EnabledSetting.Value || SerializationManager.loadingSave ||
            WorldInfoManager.Instance == null || Player.Instance == null ||
            string.IsNullOrEmpty(text) || !text.EndsWith(" place for tonight.", StringComparison.Ordinal)) return 0;

        NeuralNPC? inviter = null;
        foreach (var npc in NeuralNPC.neuralNPCs.Values)
        {
            if (npc == null || npc.npcName == NPCName.None ||
                (npc.IsCustomNPC() && npc.GetComponent<CustomNPCHandler>() == null)) continue;
            string confirmation = npc.GetFinalName() + " allows you to sleep at " + npc.Pronouns.His() + " place for tonight.";
            if (!string.Equals(text, confirmation, StringComparison.Ordinal)) continue;
            if (inviter != null)
            {
                Plugin.Log.LogWarning("Cannot extend a sleepover invitation: its NPC name is ambiguous.");
                return 0;
            }
            inviter = npc;
        }
        if (inviter == null) return 0;

        PropertyController.Dirty = true;
        PropertyController.Refresh();
        int count = 0;
        foreach (var bed in Bed.beds.ToArray())
        {
            if (bed == null || !bed.gameObject.activeInHierarchy ||
                !PropertyController.TryOwners(bed.transform.GetVector2IntPosition(), out var owners) ||
                !owners.Contains(inviter.npcName)) continue;
            // Native Bed handles expiry, save/load, and permission checks. No key,
            // plot unlock, or lasting grant is needed for an overnight invitation.
            bed.remainingFreeForUseHours = Math.Max(bed.remainingFreeForUseHours, InvitationHours);
            count++;
        }
        return count;
    }
}
