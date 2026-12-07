using System.Collections.Generic;
using UnityEngine;
using IAmJanitor.Rendering.Highlighting;
namespace LabSorting.Sorting
{
    // Only rack geometry is cached. Contents and world-space labels retain their materials.
    public sealed class RackTargetFeedback : MonoBehaviour
    {
        struct Surface { public Renderer renderer; public Material[] materials; }
        readonly List<Surface> surfaces=new List<Surface>();
        Material current;
        bool pulsing;
        ObjectHighlight outline;
        SortRack owner;
        ItemDefinition preview;
        float completionUntil;
        public bool CompletionActive=>completionUntil>Time.unscaledTime;
        public void CompletionPulse(SortRack rack){owner=rack;completionUntil=Time.unscaledTime+.75f;Show(rack,preview);}
        public void StopCompletion(){completionUntil=0;if(owner)Show(owner,preview);}
        void Update(){if(completionUntil>0&&Time.unscaledTime>=completionUntil){completionUntil=0;if(owner)Show(owner,preview);}}
        public int SurfaceCount=>surfaces.Count;
        public bool Highlighted=>current;
        void Cache(SortRack rack)
        {
            if(surfaces.Count>0)return;
            foreach(var r in rack.GetComponentsInChildren<Renderer>(true))
                if(rack.IsFrameRenderer(r))
                    surfaces.Add(new Surface{renderer=r,materials=r.sharedMaterials});
        }
        public void Show(SortRack rack,ItemDefinition type)
        {
            owner=rack;preview=type;
            // Actionable target feedback always takes priority over a celebration.
            var material=type?(rack.CanAccept(type)?rack.valid:rack.invalid):CompletionActive?rack.valid:null;
            bool pulse=CompletionActive&&!type;
            if(current==material&&pulsing==pulse)return;
            Cache(rack);current=material;pulsing=pulse;
            // Keep shelf texture and lighting. Only the rim communicates acceptance.
            if(!outline&&material)outline=LabSorting.UI.MatchingRackGuide.RackOutline(rack);
            if(!outline)return;
            if(!material){outline.Release(this,HighlightChannel.Hover);return;}
            outline.SetRequest(this,HighlightChannel.Hover,new HighlightStyle{
                color=type&&!rack.CanAccept(type)?new Color(1,.16f,.12f):LabSorting.UI.MatchingRackGuide.RackRimColor,
                widthPixels=type&&rack.CanAccept(type)?3:4,pulse=pulse||(type&&rack.CanAccept(type)),pulseFrequency=1.5f,pulseAmount=.08f,throughWalls=false});
        }
        void OnDisable(){if(outline)outline.Release(this,HighlightChannel.Hover);current=null;pulsing=false;completionUntil=0;preview=null;}
    }
}
