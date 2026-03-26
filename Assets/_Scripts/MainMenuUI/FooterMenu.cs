using UnityEngine;

public class FooterMenu : MonoBehaviour
{
    [Header("Panels")]
    public GameObject homePanel;
    public GameObject shopPanel;
    public GameObject clanPanel;

    [Header("Animators")]
    public Animator homeAnimator;
    public Animator shopAnimator;
    public Animator clanAnimator;

    private int currentTab = 0; // 0=Home, 1=Shop, 2=Clan

    void Start()
    {
        OpenTab(0);
    }

    public void OnHomeClicked() => OpenTab(0);
    public void OnShopClicked() => OpenTab(1);
    public void OnClanClicked() => OpenTab(2);

    void OpenTab(int tabIndex)
    {
        if (currentTab == tabIndex) return;

        // Reverse animation for old tab
        GetAnimator(currentTab).SetTrigger("Reverse");
        GetPanel(currentTab).SetActive(false);

        // Forward animation for new tab
        GetAnimator(tabIndex).SetTrigger("Forward");
        GetPanel(tabIndex).SetActive(true);

        currentTab = tabIndex;
    }

    GameObject GetPanel(int index)
    {
        return index == 0 ? homePanel : index == 1 ? shopPanel : clanPanel;
    }

    Animator GetAnimator(int index)
    {
        return index == 0 ? homeAnimator : index == 1 ? shopAnimator : clanAnimator;
    }
}
