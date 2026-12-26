<p align="center"><a href="README.md">English</a> · <a href="README.ru.md">Русский</a></p>

<p align="center"><img src="docs/images/logo.png" width="120" alt=""></p>
<h1 align="center">Crystalis</h1>
<p align="center">Узнайте, что замедляет работу Windows, и удалите ненужные программы вместе с остаточными файлами.</p>

<p align="center">
  <a href="https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis.exe"><img height="40" alt="Download EXE" src="https://img.shields.io/badge/Download_EXE-1759B8?style=for-the-badge"></a>
  <a href="https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis-Fast-win-x64.zip"><img height="32" alt="Smaller ZIP" src="https://img.shields.io/badge/Smaller_ZIP-344261?style=for-the-badge"></a>
</p>
<p align="center">
  <a href="https://github.com/kerness-com/Crystalis/releases/latest"><img alt="Последняя версия" src="https://img.shields.io/github/v/release/kerness-com/Crystalis?color=91e5ff&amp;labelColor=151e38"></a>
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-91e5ff?labelColor=151e38">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-c4b5fd?labelColor=151e38">
</p>

<img src="docs/images/processes-ru.png" width="100%" alt="Процессы по расходу памяти в теме «Пещера»">

## Возможности

<table>
  <tr>
    <td width="50%" valign="top"><strong>Процессы</strong>
      <ul><li>Сортируйте по нагрузке на CPU, GPU или расходу памяти.</li><li>Раскройте группу, чтобы увидеть дочерние процессы.</li></ul>
    </td>
    <td width="50%" valign="top"><strong>Удаление</strong>
      <ul><li>Сортируйте приложения по размеру или дате установки.</li><li>Выбирайте сразу несколько программ.</li></ul>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top"><strong>Остаточные файлы</strong>
      <ul><li>Проверьте, что осталось после удаления.</li><li>Сверьте пути и размеры кэшей перед очисткой.</li></ul>
    </td>
    <td width="50%" valign="top"><strong>Темы и языки</strong>
      <ul><li>Выберите готовый фон или своё фото.</li><li>Смените язык в настройках.</li></ul>
    </td>
  </tr>
</table>

## Темы

**Готовые темы** · Пещера · Лунная ночь · Sakura · Molten · Pine Tree · Тихое озеро<br>
**Языки** · Русский · English · Español · Deutsch · Français · Português · 简体中文

«Тихое озеро» меняется в течение дня по местному времени. В **Настройках** можно отключить анимацию или сохранить свою тему с фотографией и палитрой.

![Выбор фона и цветов](docs/images/settings-en.png)

<details>
<summary>Посмотреть фон темы «Пещера»</summary>

![Пещера](docs/images/cavern.png)

</details>

## Скачать

| Windows x64 | Что делать |
| --- | --- |
| [Автономный EXE](https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis.exe) | Запустите файл. Среда выполнения .NET уже включена. |
| [Компактный ZIP](https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis-Fast-win-x64.zip) | Установите .NET 8 Desktop Runtime x64, распакуйте весь архив и запустите Crystalis.exe. |
| [Контрольные суммы SHA-256](https://github.com/kerness-com/Crystalis/releases/latest/download/SHA256SUMS.txt) | В PowerShell выполните `Get-FileHash .\Crystalis.exe` и сравните хеш со строкой для этого файла. Для ZIP укажите имя архива до распаковки. |

> **Сохраните работу.** Crystalis может принудительно закрыть программы. Один процесс завершается сразу. При удалении программы её деинсталлятор может стереть настройки и данные других пользователей. Выбранные файлы кэша удаляются безвозвратно.

<details>
<summary>Как считается расход памяти и нагрузка на GPU</summary>

Верхняя панель показывает нагрузку всей системы. В списке видны доступные процессы текущего сеанса без защищённых системных процессов.

Память — это рабочий набор процесса. В сумме по группе общие страницы могут учитываться несколько раз. Нагрузка на GPU соответствует самому загруженному движку. Прочерк означает, что данных пока нет.

</details>

<details>
<summary>Выбор и защита процессов</summary>

Выбор родительского процесса включает дочерние даже в свёрнутой группе. «Выбрать все» охватывает и доступные процессы, скрытые поиском. Завершение нескольких процессов требует подтверждения.

Чтобы защитить исполняемый файл, щёлкните процесс правой кнопкой мыши. Crystalis пропускает защищённые пути при завершении, блокирует перезапуск и проверяет защиту перед удалением. На Windows и сторонние деинсталляторы эта защита не распространяется.

</details>

<details>
<summary>Удаление приложений и проверка оставшихся файлов</summary>

В разделе **Приложения** выберите программы и нажмите **Удалить**. Проверьте список во время 10-секундного отсчёта. Для MSI используется Windows Installer, для приложений Store — Appx. Для других поддерживаемых программ WinGet запрашивает тихое удаление по точному коду продукта и области установки.

В отчёте видны ошибки, запросы на перезагрузку и непроверенные пути. Проверка охватывает папку установки, известный исполняемый файл и типовые папки данных и кэша. Совпадение имени само по себе не доказывает принадлежность файла.

После успешного удаления без запроса на перезагрузку можно выбрать кэши для очистки. По умолчанию ничего не выбрано. Дополнительную папку MSI программа удаляет автоматически, только если проверила, что та пуста, не изменилась и принадлежит одному приложению.

</details>

<details>
<summary>Обновления</summary>

Crystalis проверяет стабильные выпуски при запуске и каждые 12 часов. В разделе **Настройки → О программе** можно отключить автопроверку или запустить её вручную.

При обновлении Crystalis сверяет размер и SHA-256 пакета с данными GitHub. Сохраните имя `Crystalis.exe` и используйте папку с правом записи. Для завершения полностью выйдите из программы и откройте её снова.

</details>

## Горячие клавиши

| Клавиши | Действие |
| --- | --- |
| Ctrl+F | Перейти к поиску |
| F5 | Обновить текущую вкладку |
| F11 | Переключить полноэкранный режим |
| Esc | Выйти из полноэкранного режима, очистить поиск или закрыть предупреждение |

## Сборка из исходников

Нужны Windows x64, .NET 8 SDK и стабильная версия Rust для `x86_64-pc-windows-msvc`. Запускайте тесты в интерактивном сеансе Windows.

~~~powershell
dotnet build Crystalis.sln -c Release
dotnet run --project tests -c Release --no-build
.\build.bat
.\start.bat
~~~
