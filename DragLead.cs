using System.Collections.Generic;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    readonly HashSet<int> leadIds=new HashSet<int>();
    Vector2 lead,mouseBase;

    void ClearLead(){leadIds.Clear();lead=Vector2.zero;}
    bool LeadAllowed(){
        foreach(int id in leadIds){
            Item obj;
            if(!world.TryGetValue(id,out obj))return false;
            foreach(var part in obj.parts)if(!part.rb || part.userFrozen || part.originalType!=RigidbodyType2D.Dynamic ||
                part.stamp==0 || (part.rb.constraints & RigidbodyConstraints2D.FreezePosition)!=0)return false;
        }
        return true;
    }
    void BeginLead(int id,Vector2 mouse){
        ClearLead();
        if(!scene || scene.Paused)return;
        leadIds.Add(id);
        // Build the component only on grab. Include world anchors as immovable endpoints.
        if(wiredItems.Contains(id)){
            var edges=new Dictionary<int,List<int>>();
            foreach(var wire in cables.Values){
                if(!wire || !wire.untypedJoint)continue;
                BodyAddress a,b;var j=wire.untypedJoint;
                if(!j.attachedRigidbody || !addresses.TryGetValue(j.attachedRigidbody,out a))continue;
                int other=j.connectedBody && addresses.TryGetValue(j.connectedBody,out b)?b.id:0;
                AddEdge(edges,a.id,other);if(other!=0)AddEdge(edges,other,a.id);
            }
            var queue=new Queue<int>();queue.Enqueue(id);
            while(queue.Count>0){
                List<int> neighbours;
                if(!edges.TryGetValue(queue.Dequeue(),out neighbours))continue;
                foreach(int next in neighbours){
                    if(next==0){ClearLead();return;}
                    if(leadIds.Add(next))queue.Enqueue(next);
                }
            }
        }
        if(!LeadAllowed()){ClearLead();return;}
        mouseBase=mouse;
    }
    static void AddEdge(Dictionary<int,List<int>> edges,int a,int b){
        List<int> list;
        if(!edges.TryGetValue(a,out list))edges[a]=list=new List<int>();
        list.Add(b);
    }
    void UpdateLead(){
        if(leadIds.Count==0)return;
        if(!scene || scene.Paused || !LeadAllowed()){ClearLead();return;}
        float dt=Mathf.Min(.08f,Time.unscaledDeltaTime);
        float horizon=Mathf.Clamp(playback.delay+peers[0].meanPing*.00065f,.035f,.17f);
        Vector2 mouse=scene.MousePosition;
        if(drag && Valid(mouse) && !open && peers[0].edit){
            var delta=mouse-mouseBase;
            mouseBase+=delta*(1-Mathf.Exp(-dt/horizon));
            lead=Vector2.ClampMagnitude(delta,.55f);
        }else{
            lead*=Mathf.Exp(-dt*30);
            if(lead.sqrMagnitude<.000001f)ClearLead();
        }
    }
}
}
