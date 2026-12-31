# LayoutFix

A small Windows tray program that repairs text typed in the wrong keyboard layout, Russian or English. You forget to switch, type `ghbdtn? rfr ltkf&` and get `привет, как дела?`. It also works the other way: `руддщ` becomes `hello`.

[Русский текст ниже](#по-русски)

## What it does

* Looks at the word when you press Space, Enter or Tab, and earlier when the case is very clear. Enter in a chat sends the line already repaired.
* Repairs the whole line. Short words such as `f ns` wait until a longer word shows that the layout was wrong, then they are repaired too.
* Switches the layout of the window, so you can simply go on typing.
* Understands slips and slang. It does not only look words up, it compares how likely the letters are in both languages.
* Leaves alone links, paths, mail addresses, file names, commands such as `git` and `npm`, names with `_` or capitals inside, short words in capitals, and letters mixed with digits.
* Stays silent in full screen games, in password fields and in the programs you list.

## How to start

1. Windows 10 or 11 with the usual Russian and English (US) keyboards. Nothing else has to be installed.
2. Download `LayoutFix.exe` from [Releases](https://github.com/playyota228-coder/LayoutFix/releases/latest) and start it. A blue icon with the letter Я appears near the clock.
3. If you want it always, tick "Start with Windows" in the menu of the icon. It is off at first.

The file is not signed, a certificate costs money. Windows SmartScreen or an antivirus may warn you, also because the program listens to the keyboard, as every program of this kind must. You can read the code and build it yourself, see below.

## Keys

| Key | What happens |
| --- | --- |
| Pause | Takes the last repair back. The word goes to your exceptions and is left alone from then on. |
| Pause, when nothing was repaired | Turns the last word into the other layout. |
| Click on the icon | On and off. |

## Privacy

* There is no network code in the program at all.
* Typed text is never saved and never written to a log. The current line is kept in memory only and is forgotten after Enter, a click or a change of window.
* Only your settings and your exceptions are stored, in `%APPDATA%\LayoutFix`.

## How good is it

Measured by `tools\test` on sentences written for the test, in the style of a chat:

| Text | Result |
| --- | --- |
| Russian typed in the English layout, 593 words | 99.7 % repaired by the end of the line |
| The same with slips in 4 % of the letters, 2979 words | 99.4 % repaired |
| English typed in the Russian layout, 573 words | all repaired |
| Right Russian, right Russian with slips, right English, commands and code, 4335 words | none damaged |
| Rare words that were left out of the model, one word on a line, 8249 words | 98.2 % repaired, 0.02 % damaged |

## What it cannot do

* Windows does not show it the keys of programs that run as administrator, unless LayoutFix runs as administrator too.
* Password questions inside a console look like any other text there. Click on the icon and switch it off for that moment.
* A few pairs are real words both ways. It keeps what you typed unless the rest of the line says otherwise.
* Only the standard Russian and US layouts are known.

## Build it yourself

The compiler is a part of Windows:

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

The result is `dist\LayoutFix.exe`. `dist\LayoutFix.exe --selftest > result.txt` checks it without listening to the keyboard, and `tools\test\run.ps1` runs all the checks. The model `src\model.bin` is ready. To make it again, take `en_50k.txt` and `ru_50k.txt` from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) and run `python tools\train.py FOLDER src\model.bin`.

## Licence

The code is under the MIT licence. The language model is made from the FrequencyWords lists by Hermit Dave (CC BY-SA 4.0, from OpenSubtitles), see [NOTICE](NOTICE).

---

## По-русски

Маленькая программа в трее Windows. Она исправляет текст, набранный не в той раскладке, русской или английской. Забыли переключиться, набрали `ghbdtn? rfr ltkf&`, получили `привет, как дела?`. В другую сторону тоже работает: `руддщ` станет `hello`.

### Что она делает

* Проверяет слово, когда вы нажали пробел, Enter или Tab, а в ясных случаях раньше. Enter в чате отправит уже исправленную строку.
* Исправляет всю строку. Короткие слова вроде `f ns` ждут, пока слово подлиннее не покажет, что раскладка не та, и тогда исправляются вместе с ним.
* Сама переключает раскладку окна, можно просто печатать дальше.
* Понимает опечатки и разговорные слова: не просто ищет слово в словаре, а сравнивает, насколько буквы похожи на каждый из двух языков.
* Не трогает ссылки, пути, адреса почты, имена файлов, команды вроде `git` и `npm`, имена с `_` или заглавными внутри, короткие слова заглавными и буквы вперемешку с цифрами.
* Молчит в играх на весь экран, в полях для пароля и в программах из вашего списка.

### Как запустить

1. Windows 10 или 11 с обычными раскладками, русской и английской (США). Больше ничего ставить не надо.
2. Скачайте `LayoutFix.exe` из [Releases](https://github.com/playyota228-coder/LayoutFix/releases/latest) и запустите. Возле часов появится синий значок с буквой Я.
3. Если нужна всегда, отметьте в меню значка «Запускать вместе с Windows». Сначала это выключено.

Файл не подписан, сертификат стоит денег. Windows SmartScreen или антивирус могут предупредить, ещё и потому, что программа слушает клавиатуру, иначе такие программы не работают. Код открыт, можно прочитать его и собрать программу самому.

### Клавиши

| Клавиша | Что будет |
| --- | --- |
| Pause | Отменит последнее исправление. Слово попадёт в исключения, больше его не тронут. |
| Pause, если ничего не исправлялось | Перевернёт последнее слово в другую раскладку. |
| Щелчок по значку | Включить и выключить. |

### Личное остаётся личным

* В программе вообще нет кода для сети.
* Набранный текст не сохраняется и не пишется в журнал. Текущая строка живёт только в памяти и забывается после Enter, щелчка мышкой или смены окна.
* Хранятся только настройки и ваши исключения, в папке `%APPDATA%\LayoutFix`.

### Чего она не умеет

* Windows не показывает ей клавиши программ, запущенных от имени администратора, если сама LayoutFix запущена обычно.
* Вопрос о пароле внутри консоли выглядит для неё обычным текстом. На это время выключите её щелчком по значку.
* Есть пары, где слово настоящее в обеих раскладках. Она оставит то, что вы набрали, если остальная строка не говорит о другом.
* Знает только стандартные раскладки, русскую и американскую.

### Собрать самому

Компилятор уже есть в Windows: `powershell -ExecutionPolicy Bypass -File build.ps1`. Готовый файл будет в `dist\LayoutFix.exe`.
