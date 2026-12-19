"""风味与规则分开维护。中文沿用原文，英文按原段落配对。"""
import json
from rien_markup import root

zh=json.loads((root/'resource/战斗/原文.json').read_text('utf-8-sig'))
en={
    '指令之意':[
        'Do You wish me to start a family?\n“How could a husband like you and I have met by such a twist of fate?”',
        'I started a family.\n“You shouldn’t be here right now.”\n“My work is still in progress. I intend to adorn it more beautifully, more exquisitely than anything else.”\n“…You bastard. Are you defying the Prescript?”'],
    '指令执行':[
        'Do You wish me to lose my family?\n“Darling, I’m heading north today.”\n“Ah. A parcel should arrive this afternoon. Will you take it for me, daughter?”',
        'I lost… my family.\n“Don’t go…”\n“Don’t just leave like this… Dad… Save… us…”'],
    '食指父辈':[
        'As the Prescript bade me, I waited for that moment.\nEven after my daughter left, I waited and waited.\nOne day, Limbus Company contacted me, and the Backdoor opened.\nThe terminal sounded. I knew it was time to bring my daughter home.',
        'He always felt he was imitating someone, though he could never tell whom. For a time his doubts brought him close to defying the Prescript. Then he realized whom he had come to resemble, accepted the will of the Prescript, and became a false father in full.'],
    '神谕终端【双蛇杖】':[
        'The terminal contains a metallic liquid. Technology akin to a Singularity allows it to change shape and mass.\nAs Prescripts reach the terminal, the liquid takes the form of a weapon suited to the target and the time allotted.\nOne day he received a dagger far too short for the task. He waited for it to change, but even as the deadline drew near, no useful weapon appeared. In the end, all he got was a fork. So he killed the target with it.',
        'The mightiest weapon bestowed by Hermes, the god of the City who sends Prescripts over the airwaves. A curse, too.'],
    '解放':['“Follow the Prescripts, and what is sealed will open of its own accord.”'],
    '状态.指令':['Prescripts come in many forms. Like an oracle, the form each takes is chosen without consulting its recipient.'],
    '状态.里恩的假面':['“Even the sight of it hurts. So I cover it up.”'],
    '状态.代行【赫尔墨斯】':['“Thy will be done.”'],
    '状态.指令成瘾':['Beneath his willing obedience, one can glimpse resentment toward the Prescripts.\nYet it was the mask of the Prescript that let him indulge in every pain and pleasure. In the end, even that longing turned to gratitude.'],
    '状态.灼烧着的伤口':['When that blade draws near, the wound cannot heal. Flesh once seared by its heat cooks all over again.'],
}
weapons=[
    ('用手斧将肋骨砍下时…','When cleaving ribs with a hatchet…','“Practically useless, but much better than a fork.”'),
    ('用锥将肺贯穿时…','When piercing a lung with an awl…','“I break into a cold sweat when I get this and need to slash sideways. It really doesn’t suit me.”'),
    ('用手半剑将肩膀击碎时…','When smashing a shoulder with a bastard sword…','“There’s nothing wrong with this sword. Sometimes that very lack of faults leaves something wanting. Still, anyone with the basics can wield it.”'),
    ('应该用刺剑在身体上开超过十个洞时…','When a rapier must leave over ten holes in a body…','“Longer and sharper than an awl. I like finesse, so I like rapiers.”'),
    ('应该用锤子将后脑敲碎时…','When a hammer must crush the back of a skull…','“Simple, but reliable. None of the hatchet’s half measures. When you need to smash something, this will do it.”'),
    ('应该用大剑将躯干劈开时…','When a greatsword must split a torso…','“With a sword this big and heavy, balance is everything.”\n“Best put that weight to good use.”\n“I still remember jumping from the fifth floor to assassinate a Grade 1 Fixer with it.”'),
    ('应该用长枪刺穿一个20英寸的洞时…','When a lance must bore a 20-inch hole…','“Getting this is like winning the lottery. The lance accelerates on its own. From a distance, it can punch through walls, anyone in the way, and the target beyond.”'),
    ('应该用鞭子抽落上万块肉时…','When a whip must flay away ten thousand pieces of flesh…','“Some might find it useless. I’m rather fond of it.”\n“It strips away flesh. They start bleeding, then they writhe in pain as their strength drains away.”\n“I like watching them grow weaker, little by little. In a pinch, it’ll do for strangling, too.”'),
    ('应该用镰刀…像某人一般沿着空间斩裂时…','When a scythe must… cut through space like someone I know…','“A scythe… It baffled me at first. Then I saw the Blue Reverberation fight, and something clicked.”\n“For a long time after that, the Prescripts allowed me nothing else. I know it better and like it more than any other weapon.”\n“It cuts better than anything, too. There are several ways to slice through space… Well, I’ll tell you about that another time.”')
]
for title,_,translation in weapons:
    en['状态.'+title]=[translation]

def lore(key,part=None):
    if len(zh[key])!=len(en[key]):raise ValueError(key)
    return tuple(lang[key][part] if part is not None else '\n\n'.join(lang[key]) for lang in (zh,en))
