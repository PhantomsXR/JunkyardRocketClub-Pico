"""Offline extension for mode UI. No source/player data or network services used."""
import hashlib,json,uuid
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
RES=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Localization/FriendsModes'
CODES=['en','zh-Hant','ja','ko','fr','de','es','pt-BR','it','ru','id']
# en | traditional Chinese | Japanese | Korean | French | German | Spanish | pt-BR | Italian | Russian | Indonesian
TERMS={
'高度争霸赛':'Height Challenge|高度爭霸賽|高度チャレンジ|고도 챌린지|Défi altitude|Höhenwettkampf|Desafío de altura|Desafio de altura|Sfida di altezza|Битва высот|Tantangan Ketinggian',
'改装淘汰赛':'Upgrade Knockout|改裝淘汰賽|改造サバイバル|개조 서바이벌|Élimination et améliorations|Umbau-K.-o.|Eliminación con mejoras|Eliminatória de melhorias|Eliminazione con modifiche|Выбывание с улучшениями|Eliminasi Modifikasi',
'双人合作赛 · 2v2':'Team Co-op · 2v2|雙人合作賽 · 2v2|協力対戦 · 2対2|팀 협동전 · 2대2|Coopération · 2c2|Team-Koop · 2 gegen 2|Cooperativo · 2c2|Cooperativo · 2x2|Cooperativa · 2v2|Командная игра · 2 на 2|Kerja Sama · 2v2',
'极限预算赛':'Budget Efficiency|極限預算賽|予算効率チャレンジ|예산 효율전|Efficacité budgétaire|Budget-Effizienz|Eficiencia de presupuesto|Eficiência de orçamento|Efficienza di budget|Эффективность бюджета|Efisiensi Anggaran',
'选择玩法':'Choose a mode|選擇玩法|モードを選択|모드 선택|Choisir un mode|Modus wählen|Elegir modo|Escolher modo|Scegli modalità|Выбрать режим|Pilih mode',
'交给队友改装':'Pass editing to teammate|交給隊友改裝|仲間に編集を渡す|팀원에게 편집 넘기기|Passer la modification|Bearbeitung übergeben|Ceder edición al compañero|Passar edição ao colega|Passa la modifica al compagno|Передать сборку напарнику|Serahkan edit ke rekan',
'请求接手改装':'Request editing|請求接手改裝|編集をリクエスト|편집 권한 요청|Demander la modification|Bearbeitung anfragen|Solicitar edición|Solicitar edição|Richiedi modifica|Запросить сборку|Minta giliran mengedit',
'确认队伍设计':'Approve team design|確認隊伍設計|チーム設計を承認|팀 설계 승인|Valider la fusée d’équipe|Teamentwurf bestätigen|Aprobar diseño del equipo|Aprovar projeto da equipe|Approva progetto di squadra|Подтвердить проект команды|Setujui desain tim',
'等待队友提交':'Waiting for teammate|等待隊友提交|仲間の提出待ち|팀원 제출 대기|En attente du coéquipier|Warte auf Teammitglied|Esperando al compañero|Aguardando colega|In attesa del compagno|Ожидание напарника|Menunggu rekan',
'队友改装中':'Teammate is editing|隊友改裝中|仲間が編集中|팀원이 편집 중|Modification par le coéquipier|Teammitglied bearbeitet|El compañero está editando|Colega está editando|Il compagno sta modificando|Напарник собирает|Rekan sedang mengedit',
'你在改装':'You are editing|你在改裝|あなたが編集中|내가 편집 중|Vous modifiez|Du bearbeitest|Estás editando|Você está editando|Stai modificando|Вы собираете|Anda sedang mengedit',
'与我换队':'Swap teams with me|與我換隊|自分とチーム交代|나와 팀 교환|Échanger nos équipes|Teams mit mir tauschen|Cambiar equipos conmigo|Trocar equipes comigo|Scambia squadra con me|Поменяться командами|Tukar tim dengan saya',
'队伍':'Team|隊伍|チーム|팀|Équipe|Team|Equipo|Equipe|Squadra|Команда|Tim',
'A 队':'Team A|A 隊|A チーム|A 팀|Équipe A|Team A|Equipo A|Equipe A|Squadra A|Команда A|Tim A',
'B 队':'Team B|B 隊|B チーム|B 팀|Équipe B|Team B|Equipo B|Equipe B|Squadra B|Команда B|Tim B',
'效率':'Efficiency|效率|効率|효율|Efficacité|Effizienz|Eficiencia|Eficiência|Efficienza|Эффективность|Efisiensi',
'你的高度／金币效率':'Your height per coin|你的高度／金幣效率|コインあたりの高度|코인당 고도|Votre altitude par pièce|Deine Höhe pro Münze|Tu altura por moneda|Sua altura por moeda|Altezza per moneta|Ваша высота на монету|Ketinggian per koin Anda',
'你们的最高高度':'Your team’s peak height|你們的最高高度|チームの最高高度|팀 최고 고도|Altitude maximale d’équipe|Höchste Teamhöhe|Altura máxima del equipo|Altura máxima da equipe|Altezza massima di squadra|Максимальная высота команды|Ketinggian maksimum tim',
'本轮改装':'Round workshop|本輪改裝|このラウンドの改造|이번 라운드 개조|Atelier de la manche|Rundenwerkstatt|Taller de la ronda|Oficina da rodada|Officina del turno|Мастерская раунда|Bengkel ronde',
'取消确认':'Withdraw approval|取消確認|承認を取り消す|승인 취소|Annuler la validation|Bestätigung zurückziehen|Retirar aprobación|Retirar aprovação|Ritira approvazione|Отменить подтверждение|Batalkan persetujuan',
'详情':'Details|詳情|詳細|상세|Détails|Details|Detalles|Detalhes|Dettagli|Подробнее|Detail',
'已淘汰 · 观赛':'Eliminated · Spectating|已淘汰 · 觀賽|敗退・観戦中|탈락 · 관전|Éliminé · Spectateur|Ausgeschieden · Zuschauer|Eliminado · Espectador|Eliminado · Assistindo|Eliminato · Spettatore|Выбыли · Наблюдение|Tersingkir · Menonton',
'm/金币':'m/coin|m/金幣|m/コイン|m/코인|m/pièce|m/Münze|m/moneda|m/moeda|m/moneta|м/монета|m/koin',
}
COPY={
'2–4 人 · PC × 手机 · 局域网':'2–4 players · PC × phone · LAN',
'四种玩法，一起改装。\\n不扣单人工坊金币。':'Four ways to build together.\\nYour solo coins stay safe.',
'3 分钟':'3 minutes','4 人 · 5 分钟':'4 players · 5 minutes','每轮 +30 金币':'+30 coins each round',
'每人 100 金币，3 分钟 DIY。共同发射，以最高高度判胜；同高并列。':'100 coins each. Build for 3 minutes and launch together. Highest peak wins; equal heights share a place.',
'首轮 100 金币，此后每轮追加 30。保留主瓶改装，拆件退还全价；末位淘汰并可观赛。同高先比较低花费，再比较历史最高，仍相同则本轮不淘汰；最多 5 轮。未提交视为末位。':'Start with 100 coins, then add 30 per round. Keep your main bottle; removed parts refund their full cost. Last place is eliminated and can spectate. Height ties favor lower cost, then previous best height. Exact last-place ties cause no elimination. Maximum 5 rounds. Missing submissions rank last.',
'必须 4 人，A/B 两队各 2 人。每队共用 200 金币、5 分钟和一枚火箭。交接改装权，共享设计；改装者先提交，队友再确认同一版本。两队共同发射，以高度判胜。':'Exactly 4 players: 2 on Team A and 2 on Team B. Share 200 coins, 5 minutes and one rocket per team. Pass editing control and share your design. The editor submits first, then their partner approves the same version. Both teams launch together; highest peak wins.',
'每人最多 100 金币，3 分钟。以最高高度 ÷ 实际装机金币排名（m/金币），拆下的部件不计费。同效率先比较高度，再比较低花费；仍相同并列。':'Up to 100 coins per player and 3 minutes to build. Rank by peak height divided by actual installed cost (m/coin). Removed parts cost nothing. Equal efficiency favors higher altitude, then lower cost; remaining ties share a place.',
'每轮 100 金币，3 / 2 / 2 分钟，三轮累计积分。4 人 5/3/2/1；3 人 5/3/1；2 人 3/1。同高并列。总分相同依次比较总高度、单次最高。':'100 coins each round. Build for 3 / 2 / 2 minutes over three rounds. Points: 4 players 5/3/2/1; 3 players 5/3/1; 2 players 3/1. Equal heights tie. Final points ties use total height, then best flight.',
'先由改装者提交，另一位队友确认同一版本。改装中缺少主瓶或喷口的临时设计，会在补齐后同步。':'The editor submits first; their partner approves that exact version. Temporary designs missing the main bottle or nozzle sync after those parts are restored.',
'共享设计 · 在详情中请求接手改装':'Shared design · Request editing in Details',
'取消队伍确认，继续改装':'Withdraw team approval and edit',
'其他玩家正在改装，你可以继续观看共同发射。':'Other players are editing. Stay to watch the next shared launch.',
'你已淘汰，可继续观看剩余比赛':'You are eliminated and can watch the remaining rounds.',
'保留原火箭继续改装':'Keep upgrading your original rocket',
'队友请求接手改装':'Your teammate requested editing control',
'统一 20 种材料，最多 3 瓶、24 件、六层。水＋空气，水量 10%–70%，自动安全充气。飞行、风和碰撞规则与单人工坊相同。高度精确到 0.1 m。':'20 shared materials, up to 3 bottles, 24 parts and 6 levels. Water and air; fill 10%–70%, automatic safe pressure. Flight, wind and collisions match solo play. Heights use 0.1 m precision.',
'仅好友赛，不影响正式排行榜、单人金币或生涯奖励。有效零高度参与排名；未提交没有有效成绩。':'Friends matches do not affect ranked leaderboards, solo coins or career rewards. A valid zero-height flight still ranks; missing submissions have no valid score.',
'第 {0} 轮 · {1}':'Round {0} · {1}',
}
# The existing Friends pack also uses English fallback for long explanatory copy.
RES.mkdir(exist_ok=True)
report={'offline':True,'runtimeNetworkCalls':False,'languages':{}}
for code in ['zh-Hans']+CODES:
 entries=[];fallback=[]
 for source in list(TERMS)+list(COPY):
  if code=='zh-Hans':value=source
  elif source in TERMS:value=TERMS[source].split('|')[CODES.index(code)]
  else:value=COPY[source];fallback.append(source)
  source=source.replace('\\n','\n');value=value.replace('\\n','\n')
  entries.append({'key':'modes_'+hashlib.sha256(source.encode()).hexdigest()[:12],'source':source,'value':value})
 p=RES/(code+'.json');p.write_text(json.dumps({'code':code,'entries':entries},ensure_ascii=False,indent=2)+'\n')
 meta=Path(str(p)+'.meta')
 if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nTextScriptImporter:\n  externalObjects: {}\n')
 report['languages'][code]={'entries':len(entries),'englishCopyFallback':len(fallback) if code!='en' else 0}
meta=Path(str(RES)+'.meta')
if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
(ROOT/'Design/MultiplayerV40/localization.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
print('Compiled modes UI: 12 locales,',len(entries),'entries each; long copy uses documented English fallback.')
