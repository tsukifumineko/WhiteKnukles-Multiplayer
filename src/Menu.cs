using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public partial class KnucklePanel {
 Button menuEntry;
 float menuRetry;
 TMP_FontAsset headingFont,bodyFont;
 TMP_FontAsset[] gameFonts=Array.Empty<TMP_FontAsset>();
 readonly Dictionary<Texture2D,Texture2D> masks=new Dictionary<Texture2D,Texture2D>();
 void MenuUpdate(){
  if(!InMenu()||menuEntry!=null||Time.unscaledTime<menuRetry)return;
  menuRetry=Time.unscaledTime+1;
  var canvas=GameObject.Find("Canvas - Main Menu");
  if(canvas==null)return;
  var group=canvas.transform.Find("Main Menu/Main Menu Buttons");
  if(group==null)return;
  var play=group.Find("Play Game")??group.Find("Play");
  if(play==null||play.GetComponent<Button>()==null)
   play=group.GetComponentsInChildren<Button>(true).FirstOrDefault(b=>b.transform.parent==group&&b.name.ToLowerInvariant().Contains("play"))?.transform;
  if(play==null||play.GetComponent<Button>()==null)return;
  var original=play.GetComponentInChildren<TextMeshProUGUI>(true);
  if(original==null)return;
  headingFont=original.font;
  bodyFont=Resources.FindObjectsOfTypeAll<TMP_FontAsset>().FirstOrDefault(f=>f!=null&&f.name.StartsWith("Ticketing",StringComparison.OrdinalIgnoreCase))??headingFont;
  var obj=Instantiate(play.gameObject,group,false);
  obj.name="WhiteKnukles Multiplayer";
  obj.transform.SetSiblingIndex(play.GetSiblingIndex()+1);
  var native=obj.GetComponent<UI_MenuButton>();
  if(native!=null){native.enabled=false;Destroy(native);}
  menuEntry=obj.GetComponent<Button>();
  menuEntry.onClick=new Button.ButtonClickedEvent();
  menuEntry.onClick.AddListener(Toggle);
  var label=obj.GetComponentInChildren<TextMeshProUGUI>(true);
  label.text="MULTIPLAYER";
  label.enableAutoSizing=false;
  label.font=original.font;
  label.fontSharedMaterial=original.fontSharedMaterial;
  label.fontSize=original.fontSize;
  label.fontStyle=original.fontStyle;
  label.fontWeight=original.fontWeight;
  label.characterSpacing=original.characterSpacing;
  label.textWrappingMode=TextWrappingModes.NoWrap;
  label.overflowMode=TextOverflowModes.Overflow;
  label.horizontalAlignment=HorizontalAlignmentOptions.Left;
  StartCoroutine(MatchPlay(original,label));
  if(group.GetComponent<LayoutGroup>()==null){
   var rect=(RectTransform)obj.transform;
   float gap=((RectTransform)play).rect.height+5;
   if(rect.GetSiblingIndex()+1<group.childCount&&group.GetChild(rect.GetSiblingIndex()+1) is RectTransform after){
    float delta=((RectTransform)play).anchoredPosition.y-after.anchoredPosition.y;
    if(delta>1&&delta<gap*2)gap=delta;
   }
   for(int i=rect.GetSiblingIndex();i<group.childCount;i++)if(group.GetChild(i) is RectTransform row)row.anchoredPosition+=Vector2.down*gap;
  }
  LayoutRebuilder.MarkLayoutForRebuild((RectTransform)group);
  Debug.Log("[KnucklePanel] MULTIPLAYER after "+play.name+" / "+headingFont.name+" / "+bodyFont.name);
 }
 static System.Collections.IEnumerator MatchPlay(TextMeshProUGUI play,TextMeshProUGUI label){
  yield return null;
  if(play==null||label==null)yield break;
  Canvas.ForceUpdateCanvases();
  play.ForceMeshUpdate(true);
  label.enableAutoSizing=false;
  label.fontSize=play.fontSize;
  float extra=label.GetPreferredValues("MULTIPLAYER",10000,10000).x+8-label.rectTransform.rect.width;
  if(extra>0)label.rectTransform.offsetMax+=Vector2.right*extra;
  label.ForceMeshUpdate(true);
  Debug.Log("[KnucklePanel] PLAY / MULTIPLAYER font "+label.font.name+" sizes "+play.fontSize+" / "+label.fontSize+" auto="+label.enableAutoSizing);
 }
 void FreeFonts(){
  foreach(var t in masks.Values)if(t!=null)Destroy(t);
  masks.Clear();headingFont=bodyFont=null;
 }
 // Convert the loaded game's distance field into an IMGUI alpha mask once per atlas.
 Texture2D Mask(Texture2D atlas){
  if(masks.TryGetValue(atlas,out var result))return result;
  masks[atlas]=null;
  var old=RenderTexture.active;
  var rt=RenderTexture.GetTemporary(atlas.width,atlas.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
  try{
   Graphics.Blit(atlas,rt);RenderTexture.active=rt;
   result=new Texture2D(atlas.width,atlas.height,TextureFormat.RGBA32,true,true);
   result.ReadPixels(new Rect(0,0,atlas.width,atlas.height),0,0,false);
   var pixels=result.GetPixels32();
   bool red=atlas.format==TextureFormat.R8;
   int count=0;
   for(int i=0;i<pixels.Length;i++){
    int d=red?pixels[i].r:pixels[i].a;
    byte a=(byte)Mathf.Clamp((d-101)*5,0,255);
    if(a>127)count++;
    pixels[i]=new Color32(255,255,255,a);
   }
   if(count==0||count>pixels.Length*.95f){Destroy(result);return null;}
   result.SetPixels32(pixels);result.Apply(true,true);masks[atlas]=result;
   return result;
  }catch(Exception e){if(result!=null)Destroy(result);Debug.LogWarning(e.Message);return null;}
  finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);}
 }
 bool GameText(int x,int y,int w,int h,string text,int size,int tint,bool bold,int align){
  if(string.IsNullOrEmpty(text))return true;
  TMP_FontAsset face=bold?headingFont:bodyFont;
  if(face==null||face.atlasTexture==null)return false;
  if(face.characterLookupTable==null)return false;
  foreach(char symbol in text){
   if(face.characterLookupTable.ContainsKey(symbol))continue;
   foreach(var alt in gameFonts){
    if(alt==null||alt.atlasTexture==null||alt.characterLookupTable==null||!alt.characterLookupTable.ContainsKey('H'))continue;
    bool covers=true;
    foreach(char c in text)if(!alt.characterLookupTable.ContainsKey(c)){covers=false;break;}
    if(covers){face=alt;break;}
   }
   break;
  }
  var chars=face.characterLookupTable;
  if(chars==null||!chars.TryGetValue('H',out var cap))return false;
  float width=0;
  foreach(char c in text){
   if(!chars.TryGetValue(c,out var ch)||ch.glyph.atlasIndex>=face.atlasTextures.Length)return false;
   width+=ch.glyph.metrics.horizontalAdvance;
  }
  var mask=Mask(face.atlasTexture);if(mask==null)return false;
  float height=cap.glyph.metrics.height;
  float scale=Mathf.Min((size*(bold?.92f:.82f))/Mathf.Max(1,height),w/Mathf.Max(1,width));
  if(scale*height<9&&width>0)return false;
  float pen=x+(align==1?.5f:align==2?1:0)*(w-width*scale);
  float baseline=y+(h+height*scale)*.5f;
  var previous=GUI.color;GUI.color=Hex(tint);
  foreach(char c in text){
   var glyph=chars[c].glyph;mask=Mask(face.atlasTextures[glyph.atlasIndex]);if(mask==null){GUI.color=previous;return false;}var m=glyph.metrics;var r=glyph.glyphRect;
   if(r.width>0&&r.height>0){
    var box=new Rect(pen+(m.horizontalBearingX-1)*scale,baseline-(m.horizontalBearingY+1)*scale,(r.width+2)*scale,(r.height+2)*scale);
    var uv=new Rect((r.x-1f)/mask.width,(r.y-1f)/mask.height,(r.width+2f)/mask.width,(r.height+2f)/mask.height);
    GUI.DrawTextureWithTexCoords(box,mask,uv);
   }
   pen+=m.horizontalAdvance*scale;
  }
  GUI.color=previous;return true;
 }
}
