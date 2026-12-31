using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using HarmonyLib;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    static readonly Color[] palette={Color.cyan,new Color(1,.48f,.19f),Color.green,Color.yellow,new Color(1,.47f,.78f),new Color(.54f,.56f,1),Color.white,Color.red};
    byte myColor;
    void History(string line){
        chatHistory.Add(line);
        if(typing){if(historyOffset>0)historyOffset++;DrawHistory();}
    }
    static Vector2 ScreenEdge(Vector2 point){
        var mid=new Vector2(Screen.width/2f,Screen.height/2f);
        var d=point-mid;
        return mid+d/Mathf.Max(1,Mathf.Abs(d.x)/Mathf.Max(1,mid.x-24),Mathf.Abs(d.y)/Mathf.Max(1,mid.y-24));
    }
    void Direction(Vector2 point,Color color){
        var tip=ScreenEdge(point);
        var dir=(point-new Vector2(Screen.width/2f,Screen.height/2f)).normalized;
        var side=new Vector2(-dir.y,dir.x)*5;
        var old=GUI.color;GUI.color=color;
        Stroke(tip,tip-dir*10+side);Stroke(tip,tip-dir*10-side);GUI.color=old;
    }
}
}
