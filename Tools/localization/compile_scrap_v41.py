"""Offline additions to the existing local FriendsModes pack."""
import hashlib,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Localization/FriendsModes'
CODES=['en','zh-Hant','ja','ko','fr','de','es','pt-BR','it','ru','id']
TERMS={
'已装{0}/{1}':'Used {0}/{1}|已裝{0}/{1}|装着{0}/{1}|장착{0}/{1}|Posés {0}/{1}|Verbaut {0}/{1}|Usados {0}/{1}|Usados {0}/{1}|Usati {0}/{1}|Уст. {0}/{1}|Pakai {0}/{1}',
'废品争夺赛':'Scrap Draft|廢品爭奪賽|ジャンクドラフト|고물 드래프트|Draft de récupération|Schrott-Draft|Draft de chatarra|Draft de sucata|Draft di rottami|Драфт металлолома|Draft Barang Bekas',
'我的材料':'My materials|我的材料|自分の材料|내 재료|Mes matériaux|Meine Materialien|Mis materiales|Meus materiais|I miei materiali|Мои материалы|Bahan saya',
'我的选材':'My picks|我的選材|選んだ材料|내 선택 재료|Mes choix|Meine Auswahl|Mis selecciones|Minhas escolhas|Le mie scelte|Мой выбор|Pilihan saya',
'开始选材':'Start drafting|開始選材|ドラフト開始|드래프트 시작|Commencer le draft|Draft starten|Iniciar draft|Iniciar draft|Inizia il draft|Начать драфт|Mulai draft',
'轮到你选材':'Your pick|輪到你選材|あなたの番|내 선택 차례|À vous de choisir|Du bist dran|Tu turno de elegir|Sua vez de escolher|Tocca a te|Ваш выбор|Giliran Anda',
'等待轮到你':'Waiting for your turn|等待輪到你|自分の番を待機|내 차례 대기|Attendez votre tour|Warte auf deinen Zug|Esperando tu turno|Aguardando sua vez|Attendi il tuo turno|Ожидание хода|Menunggu giliran',
'先选一份材料':'Select a material pack|先選一份材料|材料パックを選択|재료 묶음 선택|Choisir un lot|Materialpaket wählen|Elige un lote|Escolha um pacote|Scegli un pacchetto|Выберите набор|Pilih satu paket bahan',
'共享有限材料':'Limited shared materials|共享有限材料|共有の有限材料|한정 공유 재료|Matériaux partagés limités|Begrenzter Materialpool|Materiales compartidos limitados|Materiais compartilhados limitados|Materiali condivisi limitati|Общий запас материалов|Bahan bersama terbatas',
'剩余材料':'Materials left|剩餘材料|残りの材料|남은 재료|Matériaux restants|Übriges Material|Materiales restantes|Materiais restantes|Materiali rimasti|Осталось материалов|Sisa bahan',
'已选材料':'Picked materials|已選材料|選択済み材料|선택한 재료|Matériaux choisis|Gewähltes Material|Materiales elegidos|Materiais escolhidos|Materiali scelti|Выбранные материалы|Bahan terpilih',
'已装 {0} / 已选 {1}':'Used {0} / Picked {1}|已裝 {0} / 已選 {1}|装着 {0} / 選択 {1}|장착 {0} / 선택 {1}|Montés {0} / Choisis {1}|Verbaut {0} / Gewählt {1}|Usados {0} / Elegidos {1}|Usados {0} / Escolhidos {1}|Usati {0} / Scelti {1}|Установлено {0} / Выбрано {1}|Terpasang {0} / Terpilih {1}',
'{0} 件':'{0} parts|{0} 件|{0} 個|{0}개|{0} pièces|{0} Teile|{0} piezas|{0} peças|{0} pezzi|{0} шт.|{0} komponen',
'只可使用已选数量。\n拆下后可再次使用。':'Use only your picked quantities.\nRemoved parts can be reused.|只可使用已選數量。\n拆下後可再次使用。|選んだ数量だけ使用できます。\n取り外した部品は再使用できます。|선택한 수량만 사용할 수 있습니다.\n분리한 부품은 재사용할 수 있습니다.|Utilisez les quantités choisies.\nLes pièces retirées sont réutilisables.|Nur gewählte Mengen verwenden.\nEntfernte Teile sind wiederverwendbar.|Usa solo las cantidades elegidas.\nPuedes reutilizar piezas retiradas.|Use apenas as quantidades escolhidas.\nPeças removidas podem ser reutilizadas.|Usa solo le quantità scelte.\nLe parti rimosse si possono riutilizzare.|Используйте только выбранное количество.\nСнятые детали можно использовать снова.|Gunakan hanya jumlah yang dipilih.\nKomponen yang dilepas dapat dipakai lagi.',
}
COPY={
'多种玩法，一起改装。\n不扣单人工坊金币。':'Many ways to build together.\nYour solo coins stay safe.',
'共享有限材料，蛇形顺序轮流选取，共六轮。首轮选瓶身、第二轮选喷口，之后自由选材；尾翼一包三片。每手 15 秒，超时自动选择。选完后各自搭建 3 分钟，只能使用已选数量；拆下可再用，共同发射比最高高度。':'Draft from one limited shared pool in snake order for six rounds. Pick a bottle first, a nozzle second, then any available pack. Fin packs contain three pieces. Each turn lasts 15 seconds; a timeout picks automatically. Then build separately for 3 minutes using only your selected quantities. Removed parts can be reused. Launch together; highest peak wins.',
'轮流抢选共享材料 · 选完后各自造火箭':'Take turns drafting shared materials, then build your own rocket',
'6 轮选材 · 3 分钟搭建':'6 draft rounds · 3 minutes to build',
'每手 15 秒，超时自动选材。尾翼一份三片。':'15 seconds per turn. Automatic pick on timeout. Three fins per pack.',
'轮到你时，从共享材料池选择一份材料。':'On your turn, select one pack from the shared pool.',
'只可安装已选数量，拆下后可再次使用。':'Use only the quantities you picked. Removed parts can be reused.',
'剩余可装材料 · 拆下后归还':'Unused picked parts · Detaching returns parts',
'按已选材料搭建':'Build with your picks',
'共享材料 · 自己的造法':'Shared materials · Your own design',
}
report={'offline':True,'runtimeNetworkCalls':False,'languages':{}}
for code in ['zh-Hans']+CODES:
 p=OUT/(code+'.json');data=json.loads(p.read_text());bySource={e['source']:e for e in data['entries']};fallback=[]
 for source in list(TERMS)+list(COPY):
  if code=='zh-Hans':value=source
  elif source in TERMS:value=TERMS[source].split('|')[CODES.index(code)]
  else:value=COPY[source];fallback.append(source)
  bySource[source]={'key':'scrap_'+hashlib.sha256(source.encode()).hexdigest()[:12],'source':source,'value':value}
 data['entries']=list(bySource.values());p.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n')
 report['languages'][code]={'added':len(TERMS)+len(COPY),'englishCopyFallback':fallback if code not in ['en','zh-Hans'] else []}
out=ROOT/'Design/MultiplayerV41';out.mkdir(exist_ok=True);(out/'localization.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
print('Added local scrap-draft strings in 12 locales. Long-copy English fallback recorded.')
