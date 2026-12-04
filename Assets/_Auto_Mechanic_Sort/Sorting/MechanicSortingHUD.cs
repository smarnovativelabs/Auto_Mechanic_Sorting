using LabSorting.Sorting;
using UnityEngine;
using UnityEngine.UI;

// The Lab session owns gameplay; this scene-specific HUD binds its public actions.
public sealed class MechanicSortingHUD : MonoBehaviour
{
    public SortingSession session;
    public Button pick, place, drop, cycle, search, magnet;
    public Text progress, status, inventory;
    Button replay;
    Button Extra(string title,Vector2 anchor,Vector2 position)
    {
        var button=Instantiate(cycle,cycle.transform.parent);button.name=title;
        button.onClick=new Button.ButtonClickedEvent();button.GetComponentInChildren<Text>().text=title;
        var rect=(RectTransform)button.transform;rect.anchorMin=rect.anchorMax=anchor;rect.anchoredPosition=position;
        return button;
    }
    void Start()
    {
        if(GameManager.instance)GameManager.instance.EnableLoadingScreen(false);
        var upgrade=Extra("CAPACITY +",new Vector2(1,0),new Vector2(-235,345));upgrade.onClick.AddListener(session.UpgradeCapacity);
        replay=Extra("PLAY AGAIN",new Vector2(1,0),new Vector2(-85,345));replay.onClick.AddListener(()=>session.ReplayCompletedArea());
        var menu=Extra("MENU",Vector2.one,new Vector2(-85,-45));menu.onClick.AddListener(()=>{session.Save();UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");});
        var pickHold=pick.gameObject.AddComponent<LabSorting.UI.SortingHoldButton>();pickHold.session=session;
        var placeHold=place.gameObject.AddComponent<LabSorting.UI.SortingHoldButton>();placeHold.session=session;placeHold.place=true;
        drop.onClick.AddListener(session.ThrowActive);
        cycle.onClick.AddListener(session.Cycle);
        search.onClick.AddListener(()=>session.UseSearch());
        magnet.onClick.AddListener(()=>session.UseMagnet());
    }
    void Update()
    {
        progress.text = "WORKSHOP SORTING   " + session.SortedCount + " / " + session.items.Length + "   |   $" + session.Cash;
        if(replay)replay.gameObject.SetActive(session.CanReplayCompletedArea);
        inventory.text = "CARRY " + session.carried.Count + " / " + session.capacity +
            (session.Active ? "   •   " + session.Active.definition.displayName : "   •   Empty");
        status.text = session.SortedCount == session.items.Length ? "WORKSHOP COMPLETE!" : session.Message;
        pick.interactable = session.TargetItem && session.carried.Count < session.capacity;
        place.interactable = session.TargetRack && session.PlaceableType(session.TargetRack);
        drop.interactable = cycle.interactable = session.Active;
    }
}
