namespace Crystalis.UI;

internal static class Translations
{
    // Columns follow the language order in Settings after Russian and English.
    private static readonly Dictionary<string, string[]> Rows = """
Size|Tamaño|Größe|Taille|Tamanho|大小
Install date|Instalación|Installationsdatum|Installation|Instalação|安装日期
Name|Nombre|Name|Nom|Nome|名称
Interface scale|Escala de interfaz|Oberflächenskalierung|Échelle de l’interface|Escala da interface|界面缩放
Saved themes|Temas guardados|Gespeicherte Designs|Thèmes enregistrés|Temas guardados|已保存的主题
Theme name|Nombre del tema|Designname|Nom du thème|Nome do tema|主题名称
Save|Guardar|Speichern|Enregistrer|Guardar|保存
Delete theme|Eliminar tema|Design löschen|Supprimer ce thème|Apagar tema|删除主题
About|Acerca de|Über Crystalis|À propos|Sobre|关于
What's new|Novedades|Neuerungen|Nouveautés|Novidades|更新日志
Releases|Versiones|Versionen|Versions|Versões|发布记录
Report a bug|Informar de un fallo|Fehler melden|Signaler un bug|Reportar um erro|报告问题
Check GitHub automatically|Buscar en GitHub automáticamente|GitHub automatisch prüfen|Vérifier GitHub automatiquement|Verificar o GitHub automaticamente|自动检查 GitHub
Check for updates|Buscar actualizaciones|Nach Updates suchen|Rechercher des mises à jour|Procurar atualizações|检查更新
Download and install|Descargar e instalar|Herunterladen und installieren|Télécharger et installer|Transferir e instalar|下载并安装
Checking…|Buscando…|Prüfung läuft…|Vérification…|A verificar…|正在检查…
No newer release found.|No hay versiones nuevas.|Keine neuere Version verfügbar.|Aucune nouvelle version.|Sem versões novas.|没有新版本。
Downloading and verifying…|Descargando y verificando…|Download und Prüfung…|Téléchargement et vérification…|A transferir e verificar…|正在下载并验证…
Quit and reopen Crystalis to finish.|Sal y abre Crystalis de nuevo.|Crystalis beenden und neu starten.|Quittez et relancez Crystalis.|Saia e volte a abrir o Crystalis.|请退出并重新打开 Crystalis。
Update failed. Try again or open Releases.|Error al actualizar. Reintenta o abre Versiones.|Update fehlgeschlagen. Erneut versuchen oder Versionen öffnen.|Échec. Réessayez ou ouvrez Versions.|Erro. Tente de novo ou abra Versões.|更新失败，请重试或查看发布记录。
Installation requires your confirmation.|La instalación requiere confirmación.|Installation nur mit Bestätigung.|Installation après confirmation.|A instalação requer confirmação.|安装需要确认。
Replace this copy of Crystalis with|Reemplazar esta copia de Crystalis por|Diese Crystalis-Version ersetzen durch|Remplacer cette version de Crystalis par|Substituir esta versão do Crystalis por|将 Crystalis 替换为
0.6.0   Saved themes, interface scaling and automatic update checks.|0.6.0   Temas guardados, escala y actualizaciones automáticas.|0.6.0   Eigene Designs, Skalierung und automatische Updateprüfung.|0.6.0   Thèmes enregistrés, échelle et vérification automatique.|0.6.0   Temas guardados, escala e verificação automática.|0.6.0   保存主题、界面缩放和自动检查更新。
0.5.1   Proportional backgrounds for different window sizes.|0.5.1   Fondos proporcionales.|0.5.1   Proportionale Hintergründe.|0.5.1   Arrière-plans proportionnels.|0.5.1   Fundos proporcionais.|0.5.1   背景按比例缩放。
0.5.0   Refined Cave artwork and centered tabs.|0.5.0   Cueva renovada y pestañas centradas.|0.5.0   Höhle überarbeitet und Tabs zentriert.|0.5.0   Grotte améliorée et onglets centrés.|0.5.0   Gruta renovada e separadores centrados.|0.5.0   改进洞穴背景和居中的标签页。
Recommended|Recomendado|Empfohlen|Recommandé|Recomendado|建议尺寸
Fullscreen|Pantalla completa|Vollbild|Plein écran|Ecrã inteiro|全屏
My background|Mi fondo|Mein Hintergrund|Mon fond|O meu fundo|自定义背景
Click + to choose a photo in File Explorer|Pulsa + para elegir una foto|Mit + ein Foto im Explorer wählen|Cliquez sur + pour choisir une photo|Clique em + para escolher uma foto|点击 + 在文件资源管理器中选择照片
Replace photo|Cambiar foto|Foto ersetzen|Changer la photo|Trocar foto|更换照片
Remove photo|Quitar foto|Foto entfernen|Retirer la photo|Remover foto|移除照片
Match photo|Colores de la foto|Fotofarben|Couleurs de la photo|Cores da foto|提取照片配色
Apply custom theme|Aplicar tema personal|Eigenes Design anwenden|Appliquer mon thème|Aplicar tema pessoal|应用自定义主题
Right-click a process to protect it.|Haz clic derecho en un proceso para protegerlo.|Schützen Sie einen Prozess per Rechtsklick.|Faites un clic droit sur un processus pour le protéger.|Clique com o botão direito num processo para o proteger.|右键单击进程以保护它。
Accent|Acento|Akzent|Accent|Destaque|强调色
Animations|Animaciones|Animationen|Animations|Animações|动画
Appearance|Apariencia|Darstellung|Apparence|Aparência|外观
Applications|Aplicaciones|Anwendungen|Applications|Aplicações|应用程序
Apps|Apps|Apps|Applis|Apps|应用
Base|Base|Basis|Base|Base|底色
Brightness|Brillo|Helligkeit|Luminosité|Brilho|亮度
Busiest GPU engine across all processes|Motor de GPU más ocupado|Meistgenutzte GPU-Engine|Moteur GPU le plus chargé|Motor GPU mais ocupado|最繁忙的 GPU 引擎
COLOR THEME|TEMA|FARBSCHEMA|THÈME|TEMA|配色
Cancel|Cancelar|Abbrechen|Annuler|Cancelar|取消
Cancel scan|Cancelar análisis|Scan abbrechen|Annuler l’analyse|Cancelar análise|取消扫描
Cave|Cueva|Höhle|Grotte|Gruta|洞穴
Check each path. Other apps may share these files. Deletion is permanent.|Revisa las rutas. Otras apps pueden usar los archivos. El borrado es permanente.|Pfade prüfen. Andere Apps könnten diese Dateien nutzen. Löschen ist endgültig.|Vérifiez les chemins. D’autres applis peuvent utiliser ces fichiers. Suppression définitive.|Verifique os caminhos. Outras apps podem usar estes ficheiros. A eliminação é definitiva.|请检查路径。其他应用也可能使用这些文件。删除后无法恢复。
Choose photo & match colors|Elegir foto y adaptar colores|Foto wählen und Farben anpassen|Choisir une photo et adapter les couleurs|Escolher foto e adaptar cores|选择照片并匹配颜色
Close running apps and check Windows permissions. If WinGet is unavailable, use Installed apps in Windows Settings.|Cierra las apps y comprueba permisos. Sin WinGet, usa Aplicaciones instaladas de Windows.|Apps schließen und Rechte prüfen. Ohne WinGet die installierten Apps in Windows öffnen.|Fermez les applis et vérifiez les droits. Sans WinGet, utilisez les applications installées de Windows.|Feche as apps e verifique permissões. Sem WinGet, use as aplicações instaladas do Windows.|关闭应用并检查权限。若 WinGet 不可用，请使用 Windows 设置中的已安装应用。
Close selected|Finalizar|Beenden|Terminer|Terminar|结束所选
Closing…|Cerrando…|Beenden…|Fermeture…|A fechar…|正在关闭…
Completed|Listo|Fertig|Terminé|Concluído|完成
Could not check —|No se pudo comprobar —|Prüfung fehlgeschlagen —|Vérification impossible —|Falha ao verificar —|无法检查 —
Could not close these processes|No se pudieron cerrar|Beenden fehlgeschlagen|Fermeture impossible|Falha ao fechar|无法结束这些进程
Could not save this preference.|No se pudo guardar.|Speichern fehlgeschlagen.|Enregistrement impossible.|Falha ao guardar.|保存失败。
Custom|Personal|Eigene|Perso|Pessoal|自定义
Delete selected|Borrar selección|Auswahl löschen|Supprimer la sélection|Eliminar seleção|删除所选
Deselect all|Deseleccionar|Abwählen|Désélectionner|Desmarcar|取消全选
Exit|Salir|Beenden|Quitter|Sair|退出
Follows local time|Según la hora local|Nach Ortszeit|Selon l’heure locale|Segue a hora local|跟随当地时间
General|General|Allgemein|Général|Geral|常规
INSTALLED|INSTALADA|INSTALLIERT|INSTALLÉE|INSTALADA|安装日期
Important! Save your work before continuing. Crystalis may force running apps to close. Unsaved changes will be lost. Uninstalling can delete data and settings for all users. You cannot undo this in Crystalis.|Guarda tu trabajo. Crystalis puede forzar el cierre y perderás los cambios sin guardar. Se pueden eliminar datos y ajustes de todos los usuarios. No se puede deshacer.|Arbeit speichern. Crystalis kann Apps zwangsweise beenden. Ungespeicherte Änderungen gehen verloren. Daten und Einstellungen aller Benutzer können unwiderruflich gelöscht werden.|Enregistrez votre travail. Crystalis peut forcer la fermeture et les changements non enregistrés seront perdus. Les données et réglages de tous les utilisateurs peuvent être supprimés sans retour possible.|Guarde o trabalho. Crystalis pode forçar o fecho e perderá alterações não guardadas. Dados e definições de todos os utilizadores podem ser eliminados de forma irreversível.|请先保存工作。Crystalis 可能强制关闭应用，未保存的更改将丢失。卸载可能删除所有用户的数据和设置，无法撤销。
Information|Información|Information|Information|Informação|信息
Initial scan before cleanup|Análisis previo|Vor der Bereinigung|Avant nettoyage|Antes da limpeza|清理前扫描
Install path unavailable|Ruta no disponible|Installationspfad unbekannt|Chemin inconnu|Caminho desconhecido|安装路径未知
Installed applications|Aplicaciones instaladas|Installierte Apps|Applications installées|Apps instaladas|已安装应用
MEMORY|MEMORIA|SPEICHER|MÉMOIRE|MEMÓRIA|内存
Maximize or restore|Maximizar o restaurar|Maximieren oder wiederherstellen|Agrandir ou restaurer|Maximizar ou restaurar|最大化或还原
Minimize and close to tray|Minimizar y cerrar a la bandeja|Beim Schließen im Tray bleiben|Réduire et fermer dans la zone de notification|Minimizar e fechar na bandeja|最小化和关闭到托盘
Moonlight|Luna|Mondlicht|Lune|Luar|月光
NAME|NOMBRE|NAME|NOM|NOME|名称
Needs attention|Atención|Hinweis|Attention|Atenção|需要注意
No entries. Press F5 to refresh.|Sin entradas. Pulsa F5.|Keine Einträge. F5 zum Aktualisieren.|Aucune entrée. Actualisez avec F5.|Sem registos. Prima F5.|无记录。按 F5 刷新。
No matches. Try another search.|Sin resultados. Prueba otra búsqueda.|Keine Treffer. Suche ändern.|Aucun résultat. Modifiez la recherche.|Sem resultados. Altere a pesquisa.|没有匹配项，请更换搜索词。
Only this process will be stopped. Unsaved work may be lost. The executable will start without the original arguments. It may fail to reopen.|Solo se detendrá este proceso. Puedes perder cambios. Puede fallar al reiniciar sin los argumentos originales.|Nur dieser Prozess wird beendet. Ungespeicherte Arbeit kann verloren gehen. Neustart ohne ursprüngliche Argumente kann scheitern.|Seul ce processus sera arrêté. Travail non enregistré à risque. Le redémarrage sans les arguments d’origine peut échouer.|Só este processo será terminado. Pode perder alterações. O reinício sem argumentos originais pode falhar.|仅停止此进程。未保存的工作可能丢失。无原始参数重启可能失败。
Open file location|Abrir ubicación|Dateipfad öffnen|Ouvrir l’emplacement|Abrir localização|打开文件位置
Operation failed|Error|Fehler|Échec|Erro|操作失败
Panel transparency|Transparencia|Transparenz|Transparence|Transparência|面板透明度
Physical memory in use|RAM utilizada|Belegter RAM|RAM utilisée|RAM utilizada|已用物理内存
Processes|Procesos|Prozesse|Processus|Processos|进程
Protect process|Proteger proceso|Prozess schützen|Protéger le processus|Proteger processo|保护进程
Protected process|Proceso protegido|Geschützter Prozess|Processus protégé|Processo protegido|受保护进程
Protected processes|Procesos protegidos|Geschützte Prozesse|Processus protégés|Processos protegidos|受保护进程
Reading installed packages…|Leyendo paquetes…|Pakete laden…|Lecture des paquets…|A ler pacotes…|读取软件包…
Reading processes…|Leyendo procesos…|Prozesse laden…|Lecture des processus…|A ler processos…|读取进程…
Refresh (F5)|Actualizar (F5)|Aktualisieren (F5)|Actualiser (F5)|Atualizar (F5)|刷新 (F5)
Removal failed|Error al desinstalar|Deinstallation fehlgeschlagen|Échec de désinstallation|Falha ao desinstalar|卸载失败
Removed, cleanup incomplete|Limpieza incompleta|Bereinigung unvollständig|Nettoyage incomplet|Limpeza incompleta|已卸载，清理未完成
Restart process|Reiniciar proceso|Prozess neu starten|Relancer le processus|Reiniciar processo|重启进程
Restarting…|Reiniciando…|Neustart…|Redémarrage…|A reiniciar…|重启中…
Review caches|Revisar cachés|Caches prüfen|Vérifier les caches|Rever caches|检查缓存
Review your selection|Revisa la selección|Auswahl prüfen|Vérifiez la sélection|Reveja a seleção|检查选择
SIZE|TAMAÑO|GRÖSSE|TAILLE|TAMANHO|大小
Search|Buscar|Suchen|Rechercher|Pesquisar|搜索
Search by name or PID|Nombre o PID|Name oder PID|Nom ou PID|Nome ou PID|按名称或 PID 搜索
Select all|Elegir todo|Alle auswählen|Tout sélectionner|Selecionar tudo|全选
Selected memory|Memoria|Speicher|Mémoire|Memória|所选内存
Selected size|Tamaño|Größe|Taille|Tamanho|所选大小
Unsaved work in these processes will be lost.|Se perderán los cambios sin guardar.|Ungespeicherte Änderungen gehen verloren.|Les modifications non enregistrées seront perdues.|Alterações não salvas serão perdidas.|未保存的更改将丢失。
Settings|Ajustes|Einstellungen|Paramètres|Definições|设置
Show or hide child processes|Mostrar u ocultar subprocesos|Unterprozesse umschalten|Afficher les processus enfants|Mostrar processos filhos|显示或隐藏子进程
Some entries could not be read.|Error de lectura.|Lesefehler.|Erreur de lecture.|Erro de leitura.|部分条目无法读取。
Still Lake|Lago|Stiller See|Lac calme|Lago|静湖
Still running. Close it and retry.|Cierra la app y reintenta.|App schließen und erneut versuchen.|Fermez l’appli et réessayez.|Feche a app e tente novamente.|请关闭程序后重试。
Total processor usage|Uso total de CPU|CPU-Auslastung|Utilisation CPU|Uso total da CPU|CPU 总使用率
Uninstall|Desinstalar|Deinstallieren|Désinstaller|Desinstalar|卸载
Uninstalled|Desinstaladas|Deinstalliert|Désinstallées|Desinstaladas|已卸载
Unprotect|Quitar protección|Schutz aufheben|Retirer la protection|Remover proteção|取消保护
Waiting for Windows GPU counters|Esperando GPU|Warten auf GPU|Attente du GPU|A aguardar GPU|等待 GPU 计数器
Working set and its share of physical RAM. Shared pages can count more than once.|Memoria física. Las páginas compartidas pueden contarse varias veces.|RAM-Anteil. Geteilte Seiten können mehrfach zählen.|Part de RAM. Les pages partagées peuvent compter plusieurs fois.|Uso de RAM. Páginas partilhadas podem contar várias vezes.|工作集及其物理内存占比。共享页可能重复计算。
Working…|Procesando…|In Arbeit…|Traitement…|A processar…|处理中…
Quick check found no leftovers in the paths checked.|Sin restos en las rutas comprobadas.|Keine Reste in geprüften Pfaden.|Aucun résidu dans les chemins vérifiés.|Sem resíduos nos caminhos verificados.|未发现残留。
s|s|s|s|s|秒
{0} of {1} selected|{0} de {1}|{0} von {1}|{0} sur {1}|{0} de {1}|已选 {0}/{1}
{0} processes|Procesos {0}|Prozesse {0}|Processus {0}|Processos {0}|进程 {0}
{0} threads|Hilos {0}|Threads {0}|Threads {0}|Threads {0}|线程 {0}
unknown|sin tamaño|unbekannt|inconnu|desconhecido|未知
possible leftovers or unchecked paths|posibles restos o rutas sin verificar|mögliche Reste oder ungeprüfte Pfade|résidus ou chemins non vérifiés|resíduos ou caminhos por verificar|可能的残留或未检查路径
restart required.|reinicio necesario.|Neustart erforderlich.|redémarrage requis.|reinício necessário.|需要重启。
""".Split('\n').Select(line => line.TrimEnd('\r').Split('|')).ToDictionary(row => row[0]);

    internal static string Get(string text, string language)
    {
        int column = language switch { "es" => 1, "de" => 2, "fr" => 3, "pt" => 4, "zh" => 5, _ => 0 };
        return column > 0 && Rows.TryGetValue(text.TrimEnd(), out var row)
            ? row[column] + (text.EndsWith(' ') ? " " : "") : text;
    }
}
