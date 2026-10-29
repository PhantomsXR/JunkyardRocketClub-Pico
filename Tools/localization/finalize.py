"""Compile reviewed terminology over machine-assisted UI drafts, with coverage checks."""
import json,re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
CODES=['en','zh-Hant','ja','ko','fr','de','es','pt-BR','it','ru','id']
# Columns follow CODES. Product terminology and short action labels are curated explicitly.
ROWS={
'破烂火箭社':'Junkyard Rocket Club|破爛火箭社|ジャンク・ロケットクラブ|고물 로켓 클럽|Junkyard Rocket Club|Junkyard Rocket Club|Junkyard Rocket Club|Junkyard Rocket Club|Junkyard Rocket Club|Junkyard Rocket Club|Junkyard Rocket Club',
'帮助与设置':'Help & settings|幫助與設定|ヘルプと設定|도움말 및 설정|Aide et réglages|Hilfe & Einstellungen|Ayuda y ajustes|Ajuda e configurações|Aiuto e impostazioni|Помощь и настройки|Bantuan & pengaturan',
'语言':'Language|語言|言語|언어|Langue|Sprache|Idioma|Idioma|Lingua|Язык|Bahasa',
'跟随系统':'System language|跟隨系統|システム言語|시스템 언어|Langue du système|Systemsprache|Idioma del sistema|Idioma do sistema|Lingua di sistema|Язык системы|Bahasa sistem',
'选择界面语言。无需重新启动。':'Change the interface language instantly.|選擇介面語言，無需重新啟動。|表示言語はすぐに切り替わります。|화면 언어를 즉시 변경합니다.|La langue change immédiatement.|Die Sprache wird sofort geändert.|El idioma cambia al instante.|O idioma muda na hora.|La lingua cambia subito.|Язык меняется сразу.|Bahasa berubah seketika.',
'帮助':'Help|幫助|ヘルプ|도움말|Aide|Hilfe|Ayuda|Ajuda|Aiuto|Помощь|Bantuan',
'界面':'Interface|介面|画面|화면|Interface|Oberfläche|Interfaz|Interface|Interfaccia|Интерфейс|Antarmuka',
'声画':'Audio & video|聲畫|音と映像|음향·화면|Son et image|Ton & Bild|Sonido e imagen|Som e imagem|Audio e video|Звук и графика|Audio & visual',
'实验':'Experiments|實驗|実験|실험|Expériences|Experimente|Experimentos|Experimentos|Esperimenti|Опыты|Eksperimen',
'回到工坊':'Back to workshop|回到工坊|工房に戻る|작업실로|Retour à l’atelier|Zur Werkstatt|Volver al taller|Voltar à oficina|Torna in officina|В мастерскую|Ke bengkel',
'返回':'Back|返回|戻る|뒤로|Retour|Zurück|Volver|Voltar|Indietro|Назад|Kembali',
'继续改装':'Modify rocket|繼續改裝|改造する|개조하기|Modifier|Umbauen|Modificar|Modificar|Modifica|Изменить|Ubah roket',
'原样再飞':'Fly again|原樣再飛|もう一度飛ばす|다시 발사|Relancer|Erneut starten|Volar de nuevo|Voar de novo|Rilancia|Повторить|Terbang lagi',
'分享':'Share|分享|シェア|공유|Partager|Teilen|Compartir|Compartilhar|Condividi|Поделиться|Bagikan',
'试飞准备 →':'Prepare flight →|試飛準備 →|発射準備 →|발사 준비 →|Préparer →|Vorbereiten →|Preparar →|Preparar →|Prepara →|Подготовить →|Siapkan →',
'上架并发射':'To launch pad|移至發射台|発射台へ|발사대로|Vers la rampe|Zur Startrampe|A la plataforma|À plataforma|Alla rampa|На старт|Ke peluncur',
'点火发射！':'Launch!|點火發射！|発射！|발사!|Lancer !|Start!|¡Lanzar!|Lançar!|Lancia!|Пуск!|Luncurkan!',
'撤销':'Undo|復原|元に戻す|실행 취소|Annuler|Rückgängig|Deshacer|Desfazer|Annulla|Отменить|Urungkan',
'↶ 撤销':'↶ Undo|↶ 復原|↶ 元に戻す|↶ 실행 취소|↶ Annuler|↶ Rückgängig|↶ Deshacer|↶ Desfazer|↶ Annulla|↶ Отменить|↶ Urungkan',
'空气':'Air|空氣|空気|공기|Air|Luft|Aire|Ar|Aria|Воздух|Udara',
'氮气':'Nitrogen|氮氣|窒素|질소|Azote|Stickstoff|Nitrógeno|Nitrogênio|Azoto|Азот|Nitrogen',
'氦气':'Helium|氦氣|ヘリウム|헬륨|Hélium|Helium|Helio|Hélio|Elio|Гелий|Helium',
'气体实验':'Gas experiments|氣體實驗|気体の実験|기체 실험|Essais de gaz|Gasexperimente|Experimentos de gas|Experimentos com gases|Esperimenti sui gas|Опыты с газом|Eksperimen gas',
'质量':'Mass|質量|質量|질량|Masse|Masse|Masa|Massa|Massa|Масса|Massa',
'起飞质量':'Launch mass|起飛質量|発射時の質量|발사 질량|Masse au décollage|Startmasse|Masa de despegue|Massa de decolagem|Massa al lancio|Стартовая масса|Massa peluncuran',
'起飞质量 {0} g':'Launch mass {0} g|起飛質量 {0} g|発射時の質量 {0} g|발사 질량 {0} g|Masse au décollage {0} g|Startmasse {0} g|Masa de despegue {0} g|Massa de decolagem {0} g|Massa al lancio {0} g|Стартовая масса {0} г|Massa peluncuran {0} g',
'起飞 ':'Launch |起飛 |発射 |발사 |Départ |Start |Despegue |Partida |Decollo |Старт |Luncur ',
'起飞 {0} g':'Launch {0} g|起飛 {0} g|発射 {0} g|발사 {0} g|Départ {0} g|Start {0} g|Despegue {0} g|Partida {0} g|Decollo {0} g|Старт {0} г|Luncur {0} g',
'水量 {0}%':'Water {0}%|水量 {0}%|水量 {0}%|물 {0}%|Eau {0} %|Wasser {0} %|Agua {0} %|Água {0}%|Acqua {0}%|Вода {0}%|Air {0}%',
'压力 {0} 格':'Pressure {0} units|壓力 {0} 格|圧力 {0} 目盛|압력 {0}단계|Pression {0} unités|Druck {0} Einheiten|Presión {0} unidades|Pressão {0} unidades|Pressione {0} unità|Давление {0} ед.|Tekanan {0} unit',
'气压 {0} 格':'Pressure {0} units|氣壓 {0} 格|気圧 {0} 目盛|기압 {0}단계|Pression {0} unités|Druck {0} Einheiten|Presión {0} unidades|Pressão {0} unidades|Pressione {0} unità|Давление {0} ед.|Tekanan {0} unit',
'距离纪录 {0} m':'{0} m to your record|距離紀錄 {0} m|記録まで {0} m|기록까지 {0} m|À {0} m du record|{0} m bis zum Rekord|A {0} m del récord|A {0} m do recorde|A {0} m dal record|До рекорда {0} м|{0} m menuju rekor',
'个人新纪录':'New personal best|個人新紀錄|自己新記録|개인 신기록|Nouveau record|Neuer Rekord|Nuevo récord|Novo recorde|Nuovo record|Новый рекорд|Rekor pribadi baru',
'翻车现场':'Spectacular failure|翻車現場|大失敗の瞬間|실패의 순간|Échec spectaculaire|Spektakulär gescheitert|Fallo espectacular|Falha espetacular|Fallimento spettacolare|Эпичный провал|Gagal spektakuler',
'炸了。':'It burst.|爆了。|破裂した。|터졌다.|Ça a éclaté.|Geplatzt.|Explotó.|Estourou.|È esploso.|Лопнула.|Pecah.',
'水火箭为什么能飞？':'How do water rockets fly?|水火箭為什麼能飛？|水ロケットはなぜ飛ぶ？|물로켓은 왜 날까요?|Comment vole une fusée à eau ?|Wie fliegt eine Wasserrakete?|¿Cómo vuela un cohete de agua?|Como um foguete de água voa?|Come vola un razzo ad acqua?|Как летает водяная ракета?|Bagaimana roket air terbang?',
'前 10 名':'Top 10|前 10 名|トップ10|상위 10명|Top 10|Top 10|Top 10|Top 10|Top 10|Топ-10|10 teratas',
'周榜':'Weekly|週榜|週間|주간|Semaine|Woche|Semanal|Semanal|Settimanale|За неделю|Mingguan',
'总榜':'All-time|總榜|歴代|전체|Tous temps|Gesamt|Histórico|Geral|Generale|За всё время|Sepanjang masa',
'瓶身':'Bottle|瓶身|ボトル|물병|Bouteille|Flasche|Botella|Garrafa|Bottiglia|Бутылка|Botol',
'头锥':'Nose cone|頭錐|ノーズ|노즈콘|Coiffe|Spitze|Cono|Cone|Ogiva|Обтекатель|Kerucut',
'尾翼':'Fins|尾翼|フィン|날개|Ailerons|Finnen|Aletas|Aletas|Alette|Плавники|Sirip',
'连接':'Joint|連接|ジョイント|연결|Raccord|Verbinder|Unión|Conexão|Giunto|Стык|Sambung',
'加固':'Tape|加固|テープ|테이프|Ruban|Klebeband|Cinta|Fita|Nastro|Лента|Perekat',
'配重':'Weight|配重|おもり|추|Lest|Gewicht|Lastre|Lastro|Zavorra|Груз|Beban',
'功能':'Utility|功能|機能|기능|Outils|Extras|Utilidad|Utilidade|Accessori|Модули|Fungsi',
'视角':'View|視角|視点|시점|Vue|Ansicht|Vista|Câmera|Vista|Камера|Kamera',
'蓝图库':'Blueprints|藍圖庫|設計図|설계도|Plans|Baupläne|Planos|Projetos|Progetti|Чертежи|Cetak biru',
'设置自动保存':'Saved automatically|設定自動儲存|設定は自動保存|설정 자동 저장|Enregistré automatiquement|Automatisch gespeichert|Guardado automático|Salvo automaticamente|Salvataggio automatico|Сохранено автоматически|Tersimpan otomatis',
'增强对比':'High contrast|增強對比|高コントラスト|높은 대비|Contraste élevé|Hoher Kontrast|Alto contraste|Alto contraste|Contrasto elevato|Высокая контрастность|Kontras tinggi',
}
OVERRIDES={source:dict(zip(CODES,values.split('|'))) for source,values in ROWS.items()}
EN_REVIEW={
 '破烂火箭社 / 自由实验':'Junkyard Rocket Club / Free flight',
 '整流取舍':'Fairing trade-off','瓶身整流套':'Bottle fairing','瓶体':'Bottle',
 '接口完整':'Connections secure','减少动态':'Reduce motion','减弱动态':'Reduce motion',
 '小纸板翼':'S · Cardboard','大纸板翼':'L · Cardboard',
 '小塑料翼':'Plastic (S)','大塑料翼':'Plastic (L)',
 '小纸板尾翼':'Small cardboard fins','大纸板尾翼':'Large cardboard fins',
 '小塑料尾翼':'Small plastic fins','大塑料尾翼':'Large plastic fins',
 '长窄尾翼':'Long fins','短宽尾翼':'Wide fins',
 '本次目标 · 点击切换 ›':'Goal · Switch ›',
 '起飞质量 {0} g   ·   {1} 构筑成本':'Launch mass {0} g · Build cost {1}',
}
for source,value in EN_REVIEW.items():OVERRIDES.setdefault(source,{})['en']=value
for source,row in ROWS.items():assert len(row.split('|'))==len(CODES),source
catalog=json.loads((ROOT/'Tools/localization/catalog.json').read_text())
report={}
for code in CODES:
 path=ROOT/'Tools/localization/drafts'/f'{code}.json'
 if not path.exists():continue
 draft=json.loads(path.read_text())
 if not {e['key'] for e in catalog}.issubset(draft):report[code]={'complete':False,'entries':len(draft)};continue
 entries=[];format_fixes=[]
 for i,e in enumerate(catalog):
  source=e['source'];value=OVERRIDES.get(source,{}).get(code,draft[e['key']])
  if code=='ja':value=OVERRIDES.get(source,{}).get(code,json.loads((ROOT/'Tools/localization/ja-reviewed.json').read_text()).get(e['key'],value))
  if code=='en':
   value=value.replace('Broken Rocket Club','Junkyard Rocket Club').replace('rectifier sleeve','fairing').replace('rectification sleeve','fairing')
   if '质量' in source and '画面质量' not in source:value=re.sub(r'\bquality\b','mass',value,flags=re.I)
   if '耐压' in source:value=re.sub(r'withstand voltage|voltage resistance|voltage','pressure rating',value,flags=re.I)
   if '尾翼' in source:value=re.sub(r'\b(?:tail wing|tail fin|rear wing|tail)\b','fin',value,flags=re.I)
   if '格' in source:value=re.sub(r'\bGrid\b|\bGe\b','units',value,flags=re.I)
   if '首达' in source:value=value.replace('Shouda','First reached')
  if '质量' in source and not any(w in source for w in ('画质','画面质量')):
   fixes={'ja':[('品質','質量')],'ko':[('품질','질량')],'fr':[('qualité','masse')],'de':[('Qualität','Masse')],'es':[('calidad','masa')],'pt-BR':[('qualidade','massa')],'it':[('qualità','massa')],'ru':[('качества','массы'),('качеством','массой'),('качество','масса')],'id':[('kualitas','massa')]}
   for wrong,right in fixes.get(code,[]):value=value.replace(wrong,right)
  placeholders=lambda s:sorted(re.findall(r'\{\d+\}',s))
  value=value.replace('｛','{').replace('｝','}')
  if placeholders(source)!=placeholders(value):
   # Format safety is mandatory. These entries are reviewed separately, never shipped broken.
   format_fixes.append(e['key']);value=OVERRIDES.get(source,{}).get('en',json.loads((ROOT/'Tools/localization/drafts/en.json').read_text())[e['key']])
  leading=re.match(r'^\s*',source).group();trailing=re.search(r'\s*$',source).group();value=leading+value.strip()+trailing
  entries.append(dict(key=e['key'],source=source,value=value))
 dest=ROOT/f'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Localization/{code}.json'
 dest.write_text(json.dumps(dict(code=code,translationStage='machine-assisted draft with curated UI and physics terminology',entries=entries),ensure_ascii=False,indent=2)+'\n')
 report[code]={'complete':True,'entries':len(entries),'formatFallbacks':format_fixes}
(ROOT/'Design/LocalizationV28/catalog-coverage.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report,indent=2))
