using UnityEngine;
using UnityEngine.UI;

// The line of results on the Mission Complete screen. It updates when the screen appears.
[RequireComponent(typeof(Text))]
public class RunSummary : MonoBehaviour
{
    void OnEnable()
    {
        if (Inventory.Instance == null || GameStats.Instance == null)
            return;

        string badges = "";
        foreach (Badge badge in new[] { Badge.N, Badge.I, Badge.C, Badge.E })
            badges += Inventory.Instance.Has(badge) ? badge + " " : "- ";

        GetComponent<Text>().text =
            "BADGES  " + badges +
            "    DEATHS  " + GameStats.Instance.Deaths +
            "    OFFICERS DEFEATED  " + GameStats.Instance.OfficersDefeated;
    }
}
