using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
// Builds one bundle per riser that clipons/prepare_risers.py set up in Assets/RiserSource/<key>: the model, and on its
// top the slot node a clip-on or another riser goes onto. Run: -executeMethod RiserBuilder.Build
public static class RiserBuilder {
 const string Src="Assets/RiserSource",Gen="Assets/RiserGenerated",Out="D:/games/SPT-4.1.6/.codex-work/EFTClipOnSight/clipons/built";
 [Serializable] public class Info {public string key;public float lift;public float[] boundsMin,boundsMax;}

 public static void Build(){
  PlayerSettings.colorSpace=ColorSpace.Linear;
  if(AssetDatabase.IsValidFolder(Gen))AssetDatabase.DeleteAsset(Gen);
  Directory.CreateDirectory(Gen);Directory.CreateDirectory(Out);AssetDatabase.Refresh();
  var builds=Directory.GetDirectories(Src).Select(d=>BuildOne(Path.GetFileName(d))).ToArray();
  AssetDatabase.SaveAssets();
  if(BuildPipeline.BuildAssetBundles(Out,builds,BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode,BuildTarget.StandaloneWindows64)==null)throw new Exception("Build failed");
  Debug.Log("RISER_BUILD_SUCCESS "+string.Join(",",builds.Select(b=>b.assetBundleName)));
 }

 static AssetBundleBuild BuildOne(string key){
  string src=Src+"/"+key,gen=Gen+"/"+key,name="ustachae_"+key;Directory.CreateDirectory(gen);AssetDatabase.Refresh();
  var info=JsonUtility.FromJson<Info>(File.ReadAllText(src+"/info.json"));
  var mesh=new Mesh{name=name};
  using(var r=new BinaryReader(File.OpenRead(src+"/mesh.bin"))){
   int n=r.ReadInt32(),f=r.ReadInt32(),s=r.ReadInt32();
   mesh.vertices=ClipOnBuilder.R3(r,n);mesh.normals=ClipOnBuilder.R3(r,n);mesh.uv=ClipOnBuilder.R2(r,n);
   var a=new int[r.ReadInt32()];for(int j=0;j<a.Length;j++)a[j]=r.ReadInt32();mesh.SetTriangles(a,0,true);
   if(s!=1||r.BaseStream.Position!=r.BaseStream.Length)throw new Exception("Unread mesh bytes");
  }
  mesh.RecalculateTangents();mesh.RecalculateBounds();mesh.UploadMeshData(false);
  AssetDatabase.CreateAsset(mesh,gen+"/mesh_"+name+".asset");
  var body=new Material(PVS22Builder.WriteStubShader(gen)){name=name+"_body"};
  body.SetTexture("_MainTex",ClipOnBuilder.Import(src+"/albedo.png",TextureImporterType.Default,true));
  body.SetTexture("_SpecMap",ClipOnBuilder.Import(src+"/spec.png",TextureImporterType.Default,false));
  body.SetTexture("_BumpMap",ClipOnBuilder.Import(src+"/normal.png",TextureImporterType.NormalMap,false));
  AssetDatabase.CreateAsset(body,gen+"/mat_body.asset");

  var root=new GameObject(name);
  var lo=new Vector3(info.boundsMin[0],info.boundsMin[1],info.boundsMin[2]);var hi=new Vector3(info.boundsMax[0],info.boundsMax[1],info.boundsMax[2]);
  var pivot=root.AddComponent<PreviewPivot>();
  pivot.pivotPosition=(lo+hi)/2;pivot.pivotRotation=new Quaternion(0,0.7071068f,0,0.7071068f);pivot.scale=Vector3.one;
  pivot.Icon=new PreviewPivot.IconSettings{rotation=new Quaternion(0,0.8433914f,0,-0.5372996f),boundsScale=0.9f,perspective=15,orthographicSize=10};
  // The mesh node's name is the one ClipOnPlacement looks up; "clipon_riser" tells it what this is.
  var lod=new GameObject("an_pvs22_LOD0");lod.transform.SetParent(root.transform,false);
  lod.AddComponent<MeshFilter>().sharedMesh=mesh;
  var mr=lod.AddComponent<MeshRenderer>();mr.sharedMaterial=body;mr.shadowCastingMode=ShadowCastingMode.On;mr.receiveShadows=true;
  var box=lod.AddComponent<BoxCollider>();box.center=(lo+hi)/2;box.size=hi-lo;box.enabled=false;  // disabled like native mods
  new GameObject("clipon_riser").transform.SetParent(root.transform,false);
  var slot=new GameObject("mod_scope");slot.transform.SetParent(root.transform,false);slot.transform.localPosition=new Vector3(0,info.lift,0);
  slot.transform.localRotation=new Quaternion(-0.7071068f,0,0,0.7071068f);  // as every native slot node: the game turns what it puts there back by 90 degrees
  string prefab=gen+"/"+name+".prefab";PrefabUtility.SaveAsPrefabAsset(root,prefab);UnityEngine.Object.DestroyImmediate(root);
  return new AssetBundleBuild{assetBundleName="ustachae_risers/"+key+".bundle",assetNames=new[]{prefab}};
 }
}
