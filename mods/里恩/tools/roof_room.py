"""独立的 ES3 文字房和战场。按原生组件协议生成，绝不读取现成关卡。"""
from pathlib import Path
from itertools import count
import shutil, struct

MODULE, ROOM, SCENE = 'RIENBOSS', 'RIENROOF', 'RIENASHES'
BOSS, SEAT = 886301, 886180
COVER = 'rien_roof'
# 2000×1200 原图坐标。每排楼景两片首尾相接，共用一个贴图键，地面遮挡第 522 行以下。
# 节点、源图、透明度、水平中心、顶边、宽度。立柱和窗格随远景横移，不参与升降。
LAYERS = [
    ('','battle_house_spiders_rooftop_ashes',1,1000,0,2000),
    ('_fall','back_structure_prob02',.83,1350,522-622,260*622/691),
    ('_fall_next','back_structure_prob02',.83,1350,522-1244,260*622/691),
    ('_rise','back_structure01',.89,1000,0,2000),
    ('_rise_next','back_structure01',.89,1000,744,2000),
    ('_pole','back_pole_ashes',.96,1000,0,2000),
    ('_wall','floor_wall_ashes',1,1000,0,2000),
    ('_floor','floor_ashes',1,1000,522,2000),
]
FOG = [
    ('back_fog03_ashes', .20, .79), ('back_fog02_ashes', .13, 1.00),
    ('back_fog01_ashes', .12, .93), ('floor_fog03_ashes', .12, -.42),
    ('floor_fog02_ashes', .18, -.60), ('floor_fog01_ashes', .14, -.86),
]
def ref(key): return {'_ES3Ref':str(key)}
def asset(kind,key): return dict(ReferenceType=kind,Key=key)
def v(x,y,z=0): return dict(x=x,y=y,z=z)
def white(a=1): return dict(r=1,g=1,b=1,a=a)
def entry(name,value): return {'__type':name+',Assembly-CSharp','value':value}
def track(key=''):
    return dict(DefaultAudio=dict(AudioRes=None,AudioReference=asset(1,key),Volume=1,FadeTime=1),AudioTriggers=[])
def room(kind,module,key):
    return dict(__type=kind+'RoomConfig,Assembly-CSharp',ModuleKey=module,RoomKey=key,
                Localization_RoomName=None,Auido=track(),Battlefield=None,IsActiveTransferMap=False,
                NodeKeys=[],NpcKeys=[],DoorKeys=[],WayKeys=[],PerformaceStatusKeys=[],
                DefaultBattleScene=None,OverrideBattleScenes=[])

class Nodes:
    def __init__(self,start):
        self.ids=count(start)
        self.root={'transformID':self.uid(),'children':[]}
    def uid(self): return str(next(self.ids))
    def component(self,node,kind,**kwargs):
        comp=dict(__type=kind,_ES3Ref=self.uid(),goID=node['_ES3Ref'],**kwargs)
        node['components'].append(comp)
        return comp
    def node(self,parent,name,x=0,y=0,scale=1):
        n=dict(_ES3Ref=self.uid(),transformID=self.uid(),layer=0,tag='Untagged',name=name,
               hideFlags=0,active=True,children=[],components=[])
        tr=self.component(n,'Transform',parent=ref(parent['transformID']),localPosition=v(x,y),
            localRotation=dict(x=0,y=0,z=0,w=1),localScale=v(scale,scale,1),siblingIndex=len(parent['children']))
        tr['_ES3Ref']=n['transformID']
        parent['children'].append(n)
        return n
    def build(self,config,battle=False):
        design=self.node(self.root,'DesignRoot')
        common=self.node(design,'Common')
        branch=self.node(design,'Branch01')
        self.component(design,'MapRoomDesignRoot,Assembly-CSharp',Common=ref(common['transformID']),Branchs=[],
            BranchDatas=[dict(Index=0,CanLoopActive=False,IsJoinCheck=False,Checks=[],Node=ref(branch['transformID']))])
        if battle:
            node=self.node(design,'BattleNode')
            def formation(name,side):
                group=self.node(node,name)
                data=[]
                for n,label in enumerate(('One','Two','Three'),1):
                    poses=self.node(group,label)
                    points=[]
                    for i in range(n):
                        x,y=([(1.84,-.23),(2.59,.05),(3.32,-.35)] if side>0 else
                             [(-.94,-.39),(-.38,.10),(-1.88,-.12)])[i]
                        point=self.node(poses,'Node_'+str(i),x,y)
                        points.append({k:a for k,a in point['components'][0].items() if k!='__type'})
                    data.append(dict(Type=n,PosNodes=points))
                return data
            self.component(node,'BattleRoomNodeData,Assembly-CSharp',HeroPosDatas=formation('Hero',-1),
                EnemyPosDatas=formation('Enemy',1),ObserverPosDatas=dict(Type=100,PosNodes=[]))
        self.art=self.node(self.root,'ArtRoot')
        result=dict(Room=entry('BaseRoomConfig',config),Art=dict(__type='GameObject',value=self.art),
                    Design=dict(__type='GameObject',value=design))
        if battle:
            light=self.node(self.root,'LightRoot')
            lamp=self.node(light,'DefaultLight')
            data=self.component(lamp,'UnityEngine.Rendering.Universal.Light2D,Unity.RenderPipelines.Universal.2D.Runtime',
                m_LightType=4,m_BlendStyleIndex=0,m_Color=white(),m_Intensity=1,
                m_ApplyToSortingLayers=[0,-311234991,-662981373,1679819639])
            self.component(lamp,'CustomLight2D,Assembly-CSharp',Config=dict(LightTag=None,LightType=4,
                LightColor=white(),LightIntensity=1,LightOrder=0,LightSprite=asset(1021,None),
                RadiusInner=0,RadiusOuter=1,InnerSpotAngle=0,OuterSpotAngle=360,FalloffStrength=0))
            self.component(light,'MapRoomLightRoot,Assembly-CSharp',Branchs=[dict(UseBranchIds=[0],
                Node=ref(lamp['transformID']))],DefaultLight=ref(data['_ES3Ref']))
            result['Light']=dict(__type='GameObject',value=light)
        return result
    def layer(self,key,texture,order,w,h,alpha,x,y,width):
        node=self.node(self.art,key,x=x,y=y,scale=width*64/w)
        size=dict(x=w/64,y=h/64)
        cfg=dict(EffectSetConfig=False,SpriteTexture=asset(1021,texture),SortName='BG',SortOrder=order,
            FlipX=False,FlipY=False,SpriteColor=white(alpha),SpriteMaskMode=0,IsCustomPivot=True,
            SpritePivot=dict(x=.5,y=.5),RenderDrawMode=0,SpriteSizeX=1,SpriteSizeY=1,TileMode=0,StartSpriteSize=size)
        self.component(node,'CustomSpriteRenderEditor,Assembly-CSharp',Config=cfg)
        self.component(node,'UnityEngine.SpriteRenderer,UnityEngine.CoreModule',size=size,color=white(alpha),
            maskInteraction=0,flipX=False,flipY=False,spriteSortPoint=1,enabled=True,sortingLayerName='BG',
            sortingLayerID=1679819639,sortingOrder=order,renderingLayerMask=1)

def build(dest,parts,partner,read,save,text,root):
    sources=root/'resource/屋顶'
    def register(path,folder,key,*kinds):
        target=dest.parent/'Texture'/folder/(key+'.png')
        target.parent.mkdir(exist_ok=True,parents=True)
        shutil.copyfile(path,target)
        for kind in kinds:
            parts.setdefault(str(kind),[]).append(dict(Key=key,Path='Resources/Texture/'+folder+'/'+key,Ext='.png'))
    for actor in ('father','daughter','manager'):
        register(sources/'战前'/(actor+'.png'),'HeadIcon','rien_prologue_'+actor,1001)
    register(sources/'ryoshu.png','BuffIcon','rien_ryoshu',1007)
    buff=read(dest/'Game/Buff/886153.txt')
    buff['Data']['value'].update(Id=SEAT,Name=text('良秀位','seat.name','Ryōshū'),
        Des=text('<color=#FF5353>良秀位死亡时，接待失败。</color>\n\n'
                          '<color=#B48559><i>良秀使用了调查员的人格卡进行了投影......\n'
                          '人格对应着镜中世界下罪人们所属不同势力的可能性，但丁从引擎中抽取人格卡和E.G.O并装备在终端上，进入战斗时，被插入凹槽的人格卡和E.G.O就会反映到罪人们身上。提取的范围为罪人们从过去到未来的3年之内，但这一范围会在瓦尔普吉斯之夜发生时变为10年。说不定范围还会扩大到比这更大的区间。</i></color>',
                          'seat.desc',
                          '<color=#FF5353>If the Investigator in Ryōshū’s place dies, the reception fails.</color>\n\n'
                          '<color=#B48559><i>Ryōshū projected herself using the Investigator’s Identity card......\n'
                          'Identities reflect the possibility that Sinners belong to different factions in Mirror Worlds. Dante extracts Identity cards and E.G.O from the Engine and equips them on the terminal. When battle begins, the cards and E.G.O slotted into the terminal are reflected onto the Sinners. Extraction normally reaches three years into their past or future. During Walpurgis Night, the range extends to ten years. Perhaps it will stretch even further.</i></color>'),
        IconPathReference=asset(1007,'rien_ryoshu'),
        IconPath='UI/Textures/Icon/Buff/rien_ryoshu',BuffEffectType=0,IsDeathClear=False,Events=[],Arrts=[])
    save(dest/f'Game/Buff/{SEAT}.txt',buff)
    exclude={'HeadCoverIcon','PartnerId','MythicalItemList','MagicUnlockList','EndingKeys','ExItems',
             'ModuleKey','EditorSheetKey','DefaultUnLock','Speed_Extra'}
    boss={k:a for k,a in partner.items() if k not in exclude}
    moves=[]
    for i in range(886121,886130):
        name=read(dest/f'Game/BattleSkill/{i}.txt')['Data']['value']['Name']['InputText']
        moves.append(dict(partner['AI']['CommonActions'][0],Name=name,Id=i,Priority=0))
    boss.update(CharacterId=BOSS,CharacterType=0,CanControlInBattle=False,HP_Extra=partner['HP_Extra']+80,
                ItemWeaponBindList=dict(Type=7,Ids=[886111]),BaseWeapon=886111,
                ItemEquipmentBindList=dict(Type=7,Ids=[886116,886365,886364]),
                AI=dict(CommonActions=moves,FixedOrderAction=False,RandomAction=True,ReserveAfterSelect=False,Strategys=[]))
    from roof_content import install
    install(dest,boss,read,save,text,register,sources)
    save(dest/f'Game/Charator/{BOSS}.txt',dict(Data=entry('MOD.CharacterData',boss)))
    base=dest/'GameModules'
    medicine=[(30060,25,10),(30055,50,5),(30052,50,5),(30058,100,5),(30059,100,5),
              (30057,200,5),(10658,200,5),(3012,500,5),(30056,500,5),(1024,500,5)]
    shop=dict(ShopKey='医院药店',ShopRoleId=628,RoleImgPath=None,IsUseSceneRole=False,
              RoleImgReference=asset(1019,COVER),CanSell=False,ShopMoney=100000,
              ShopItemData=[dict(ItemId=i,Price=p,Count=n) for i,p,n in medicine],
              OpenOpt=[],CloseOpt=[],TouchRoleCheck=[],TouchRoleOpt=[],ItemOptDatas=[],OverridePriceConfig=False,
              PriceSucOpt=dict(Checks=[],options=[]),PriceFailOpt=dict(Checks=[],options=[]))
    index_key='rien_roof_call_new_index'
    intro=dict(Localization_Name=text('蜘蛛巢 屋顶','roof.title','House of Spiders · Rooftop'),
               Localization_Des=text('良秀紧紧抓着蜘蛛丝，从奈落中爬出，缓步走来。挡在她面前的，正是被称为“食指父辈”的人......','roof.intro',
               'Clutching the spider’s thread, Ryōshū climbs out of the abyss and slowly approaches. The man blocking her way is the one known as the Index Father......'),
               ModuleCover=None,ModuleCoverReference=asset(1009,COVER),Audio=track(index_key)['DefaultAudio'],
               Year=0,Freedom=2,Duration=1,PrefabRoleId=0,ItemList=dict(Type=0,Names=[],Ids=[]),BeforeStartConfig=None)
    module=dict(EditionKey=0,ShowOrder=999,IsLock=False,IsGuide=False,ModuleKey=MODULE,Type=1,IntroduceConfig=intro,
                Stages=[dict(Name=MODULE,Rooms=[dict(IsBornRoom=True,ModuleKey=MODULE,DataKey=ROOM,ActiveBranchId=0)])],
                Map=dict(BigMapKey=None,MapKeys=[]),MeshMap=dict(Configs=[]),Shop=[shop],PersonDialog=dict(PersonDialogs=[]),TeamLimit=3)
    save(base/MODULE/'ModuleForm.txt',dict(Module=entry('ModuleConfig',module),
        ModuleRecord=entry('RecordSignConfig',dict(ChaptRecordConfigs=[],ChaptClueConfigs=[],ModuleKey=MODULE))))
    lobby=room('Text',MODULE,ROOM)
    lobby.update(Localization_RoomName=text('蜘蛛巢 屋顶','roof.room','Rooftop'),
        DefaultBattleScene=SCENE,Battlefield=dict(DefaultBattleScene=SCENE,OverrideBattleScenes=[]),
        ResTrigger=dict(DefaultRoomCover=asset(1013,COVER),CoverYOffest=0,DefaultIcon=asset(0,None),
            DefaultNormalDesc=text('屋顶尽头，戴着白色面具的男人正等待你的回答。','roof.desc',
                'A man in a white mask waits for your answer at the far end of the rooftop.'),
            DefaultEffectDesc=text(''),TriggerDatas=[]))
    # 选中剧本、准备房间和原生 AVG 对话使用同一曲，进入战场再切 SAIKAI。
    prelude=sources/'Call_New_Index.ogg'
    target=dest.parent/'Audio/BGM'/(index_key+prelude.suffix)
    target.parent.mkdir(exist_ok=True,parents=True)
    shutil.copyfile(prelude,target)
    parts.setdefault('1',[]).append(dict(Key=index_key,Path='Resources/Audio/BGM/'+index_key,Ext=prelude.suffix))
    lobby['Auido']=track(index_key)
    save(base/MODULE/'Room'/f'{ROOM}.txt',Nodes(8863011000000000).build(lobby))
    battle=room('Battle','战斗场景',SCENE)
    battle.update(IsNoise=False,CameraSize=2.8,CameraOffset=dict(x=0,y=0),SceneType=0)
    # 仅在本地有独立音源时注册原生战场 BGM，短片不接管音乐播放和进度。
    music=next((p for p in (sources/'SAIKAI.ogg',sources/'SAIKAI.mp3') if p.is_file()),None)
    if music:
        key='rien_roof_saikai'
        target=dest.parent/'Audio/BGM'/(key+music.suffix)
        target.parent.mkdir(exist_ok=True,parents=True)
        shutil.copyfile(music,target)
        parts.setdefault('1',[]).append(dict(Key=key,Path='Resources/Audio/BGM/'+key,Ext=music.suffix))
        battle['Auido']=track(key)
    nodes=Nodes(8863012000000000)
    scene=nodes.build(battle,True)
    for i,(suffix,stem,alpha,cx,top,width) in enumerate(LAYERS):
        key=COVER+suffix
        texture=key.removesuffix('_next')
        png=sources/(stem+'.png')
        with png.open('rb') as f: w,h=struct.unpack('>II',f.read(24)[16:])
        if key==texture:
            register(png,'SceneTexture',texture,*([1021] if i else [1009,1013,1019,1021]))
        nodes.layer(key,texture,i-len(LAYERS)-10,w,h,alpha,(cx-1000)*.006,
                    round((600-top-width*h/w/2)*.006,8),width*.006)
    for i,(stem,alpha,y) in enumerate(FOG,1):
        key=COVER+'_fog'+str(i)
        png=sources/(stem+'.png')
        with png.open('rb') as f: w,h=struct.unpack('>II',f.read(24)[16:])
        register(png,'SceneTexture',key,1021)
        nodes.layer(key,key,i-11,w,h,alpha,0,y,13.2)
    save(base/'ZHANDOUCHANGJING/Room'/f'{SCENE}.txt',scene)
