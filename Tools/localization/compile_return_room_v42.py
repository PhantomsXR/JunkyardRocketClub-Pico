"""Offline room-navigation translations; extends the existing local FriendsModes pack."""
import hashlib,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Localization/FriendsModes'
CODES=['en','zh-Hant','ja','ko','fr','de','es','pt-BR','it','ru','id']
TERMS={
'返回房间':'Return to room|返回房間|ルームに戻る|방으로 돌아가기|Retour au salon|Zum Raum zurück|Volver a la sala|Voltar à sala|Torna alla stanza|Вернуться в комнату|Kembali ke ruang',
'已返回房间':'Back in room|已返回房間|ルームに戻りました|방에 돌아옴|De retour au salon|Zurück im Raum|De vuelta en la sala|De volta à sala|Di nuovo nella stanza|В комнате|Sudah kembali ke ruang',
'查看比赛结果':'Reviewing results|查看比賽結果|結果を確認中|결과 확인 중|Consulte les résultats|Sieht Ergebnisse an|Revisando resultados|Vendo resultados|Sta guardando i risultati|Просматривает результаты|Melihat hasil',
'等待其他玩家返回':'Waiting for players|等待其他玩家返回|ほかのプレイヤーを待機|다른 플레이어 대기|En attente des joueurs|Warte auf Mitspieler|Esperando jugadores|Aguardando jogadores|In attesa dei giocatori|Ожидание игроков|Menunggu pemain lain',
'等待其他玩家返回房间':'Waiting for players to return|等待其他玩家返回房間|ほかのプレイヤーの帰還待ち|다른 플레이어의 복귀 대기|En attente du retour des joueurs|Warte auf Rückkehr der Mitspieler|Esperando que vuelvan los jugadores|Aguardando a volta dos jogadores|In attesa del ritorno dei giocatori|Ожидание возвращения игроков|Menunggu pemain kembali ke ruang',
'离开房间并返回工坊':'Leave room for workshop|離開房間並返回工坊|ルームを退出して工房へ|방을 나가 작업실로|Quitter pour l’atelier|Raum verlassen, zur Werkstatt|Salir al taller|Sair para a oficina|Esci e torna in officina|Выйти в мастерскую|Keluar ke bengkel',
'离开并返回工坊':'Leave for workshop|離開並返回工坊|退出して工房へ|나가서 작업실로|Quitter vers l’atelier|Verlassen zur Werkstatt|Salir al taller|Sair para a oficina|Esci verso l’officina|Выйти в мастерскую|Keluar ke bengkel',
'返回房间后，可以与当前成员再来一局':'Return to the room to play again with this group.|返回房間後，可以與目前成員再來一局。|ルームに戻ると同じメンバーでもう一度遊べます。|방으로 돌아가 같은 멤버와 다시 플레이할 수 있습니다.|Retournez au salon pour rejouer avec ce groupe.|Kehre in den Raum zurück, um mit dieser Gruppe erneut zu spielen.|Vuelve a la sala para jugar otra partida con este grupo.|Volte à sala para jogar outra partida com este grupo.|Torna nella stanza per giocare ancora con questo gruppo.|Вернитесь в комнату, чтобы сыграть снова с теми же игроками.|Kembali ke ruang untuk bermain lagi bersama grup ini.',
'本局已经结束，请使用最新房间状态':'This match has ended. Use the updated room state.|本局已經結束，請使用最新房間狀態。|この試合は終了しました。最新のルーム情報をご確認ください。|경기가 종료되었습니다. 최신 방 상태를 확인하세요.|Cette partie est terminée. Consultez le salon actualisé.|Diese Partie ist beendet. Verwende den aktuellen Raumstatus.|Esta partida ha terminado. Usa el estado actualizado de la sala.|Esta partida terminou. Use o estado atualizado da sala.|La partita è terminata. Usa lo stato aggiornato della stanza.|Матч завершён. Используйте актуальное состояние комнаты.|Pertandingan telah berakhir. Gunakan status ruang terbaru.',
}
for code in ['zh-Hans']+CODES:
 p=OUT/(code+'.json');data=json.loads(p.read_text());entries={e['source']:e for e in data['entries']}
 for source,row in TERMS.items():
  entries[source]={'key':'room_'+hashlib.sha256(source.encode()).hexdigest()[:12],'source':source,'value':source if code=='zh-Hans' else row.split('|')[CODES.index(code)]}
 data['entries']=list(entries.values());p.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n')
print('Added room navigation strings in 12 offline locales.')
