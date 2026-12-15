using System;
using System.Collections.Generic;
using System.Globalization;

namespace X14FanControl
{
    /// <summary>
    /// User interface languages. The English text is the key; every other language has one entry per key.
    /// A missing translation falls back to English.
    /// </summary>
    public static class L
    {
        public static readonly string[] Codes = { "en", "de", "fr", "es", "it", "ru", "tr", "zh" };
        public static readonly string[] NativeNames =
            { "English", "Deutsch", "Français", "Español", "Italiano", "Русский", "Türkçe", "中文（简体）" };

        public const string Default = "en";

        private static readonly Dictionary<string, string[]> table = new Dictionary<string, string[]>();
        private static int index;   // 0 = English, 1 = German, ...

        public static string Code { get { return Codes[index]; } }
        public static CultureInfo Culture { get; private set; }

        static L()
        {
            Culture = CultureInfo.InvariantCulture;
            Fill();
        }

        public static bool IsSupported(string code)
        {
            return Array.IndexOf(Codes, code) >= 0;
        }

        public static void Set(string code)
        {
            int i = Array.IndexOf(Codes, code);
            index = i < 0 ? 0 : i;
            try { Culture = CultureInfo.GetCultureInfo(index == 7 ? "zh-CN" : Codes[index]); }
            catch { Culture = CultureInfo.InvariantCulture; }
        }

        /// <summary>Translation of an English text.</summary>
        public static string T(string en)
        {
            if (index == 0) return en;
            string[] tr;
            if (table.TryGetValue(en, out tr) && index - 1 < tr.Length && !string.IsNullOrEmpty(tr[index - 1])) return tr[index - 1];
            return en;
        }

        /// <summary>Translation with {0}, {1}, ... placeholders.</summary>
        public static string F(string en, params object[] args)
        {
            return string.Format(T(en), args);
        }

        /// <summary>Text for a label in front of a field: "Hysteresis:", French "Hystérésis :", Chinese "迟滞：".</summary>
        public static string Colon(string en)
        {
            string t = T(en);
            if (Code == "fr") return t + " :";
            if (Code == "zh") return t + "：";
            return t + ":";
        }

        /// <summary>Upper case for the gaming layout, using the rules of the language (Turkish i → İ).</summary>
        public static string Up(string text)
        {
            // brand names keep their spelling (Turkish upper case would give "WİNDOWS")
            return text.ToUpper(Culture).Replace("ß", "SS").Replace("WİNDOWS", "WINDOWS").Replace("GİTHUB", "GITHUB");
        }

        /// <summary>Translated and upper case.</summary>
        public static string TU(string en)
        {
            return Up(T(en));
        }

        // Order of the translations: de, fr, es, it, ru, tr, zh
        private static void Add(string en, string de, string fr, string es, string it, string ru, string tr, string zh)
        {
            table[en] = new[] { de, fr, es, it, ru, tr, zh };
        }

        private static void Fill()
        {
            // ---------------------------------------------------------------- general
            Add("Demo mode, simulated values", "Demo-Modus, simulierte Werte", "Mode démo, valeurs simulées", "Modo demo, valores simulados",
                "Modalità demo, valori simulati", "Демо-режим, смоделированные значения", "Demo modu, simüle edilen değerler", "演示模式，模拟数值");
            Add("Fan", "Lüfter", "Ventilateur", "Ventilador", "Ventola", "Вентилятор", "Fan", "风扇");
            Add("System", "System", "Système", "Sistema", "Sistema", "Система", "Sistem", "系统");
            Add("Processor", "Prozessor", "Processeur", "Procesador", "Processore", "Процессор", "İşlemci", "处理器");
            Add("Power", "Leistung", "Puissance", "Potencia", "Potenza", "Мощность", "Güç", "功耗");
            Add("of", "von", "sur", "de", "di", "из", "/", "/");
            Add("off", "aus", "arrêt", "apagada", "spenta", "выкл.", "kapalı", "关闭");
            Add("active", "aktiv", "actif", "activo", "attivo", "активно", "etkin", "已启用");
            Add("rpm", "U/min", "tr/min", "rpm", "giri/min", "об/мин", "dev/dk", "转/分");
            Add("Temp", "Temp", "Temp", "Temp", "Temp", "Темп.", "Sıcaklık", "温度");
            Add("Speed", "Drehzahl", "Vitesse", "Velocidad", "Velocità", "Обороты", "Devir", "转速");
            Add("Mode", "Modus", "Mode", "Modo", "Modalità", "Режим", "Mod", "模式");
            Add("Error", "Fehler", "Erreur", "Error", "Errore", "Ошибка", "Hata", "错误");
            Add("Exit", "Beenden", "Quitter", "Salir", "Esci", "Выход", "Çıkış", "退出");
            Add("Open", "Öffnen", "Ouvrir", "Abrir", "Apri", "Открыть", "Aç", "打开");
            Add("Starting…", "Starte…", "Démarrage…", "Iniciando…", "Avvio…", "Запуск…", "Başlatılıyor…", "正在启动…");

            // ---------------------------------------------------------------- modes
            Add("Fan mode", "Lüftermodus", "Mode du ventilateur", "Modo del ventilador", "Modalità ventola", "Режим вентилятора", "Fan modu", "风扇模式");
            Add("Automatic (Acer)", "Automatisch (Acer)", "Automatique (Acer)", "Automático (Acer)", "Automatica (Acer)", "Авто (Acer)", "Otomatik (Acer)", "自动 (Acer)");
            Add("Automatic", "Automatik", "Automatique", "Automático", "Automatico", "Авто", "Otomatik", "自动");
            Add("Auto", "Auto", "Auto", "Auto", "Auto", "Авто", "Otomatik", "自动");
            Add("Maximum", "Maximum", "Maximum", "Máximo", "Massima", "Максимум", "Maksimum", "最大");
            Add("Manual (fixed %)", "Manuell (feste %)", "Manuel (% fixe)", "Manual (% fijo)", "Manuale (% fissa)", "Вручную (фикс. %)", "Manuel (sabit %)", "手动（固定 %）");
            Add("Manual", "Manuell", "Manuel", "Manual", "Manuale", "Вручную", "Manuel", "手动");
            Add("Manual ({0} %)", "Manuell ({0} %)", "Manuel ({0} %)", "Manual ({0} %)", "Manuale ({0} %)", "Вручную ({0} %)", "Manuel ({0} %)", "手动 ({0} %)");
            Add("Fan curve", "Lüfterkurve", "Courbe du ventilateur", "Curva del ventilador", "Curva ventola", "Кривая вентилятора", "Fan eğrisi", "风扇曲线");
            Add("Curve", "Kurve", "Courbe", "Curva", "Curva", "Кривая", "Eğri", "曲线");
            Add("Emergency", "Notfall", "Urgence", "Emergencia", "Emergenza", "Авария", "Acil durum", "紧急");
            Add("target", "Ziel", "cible", "objetivo", "obiettivo", "цель", "hedef", "目标");
            Add("Acer control", "Acer-Steuerung", "Contrôle Acer", "Control de Acer", "Controllo Acer", "Управление Acer", "Acer kontrolü", "Acer 控制");
            Add("Laptop controls itself", "Laptop regelt selbst", "Le PC régule seul", "El portátil regula solo", "Il portatile regola da sé",
                "Ноутбук управляет сам", "Dizüstü kendisi yönetir", "笔记本自行调节");
            Add("Full cooling power", "Volle Kühlleistung", "Refroidissement maximal", "Refrigeración máxima", "Massimo raffreddamento",
                "Полное охлаждение", "Tam soğutma gücü", "全力散热");
            Add("Fixed speed", "Feste Drehzahl", "Vitesse fixe", "Velocidad fija", "Velocità fissa", "Фиксированные обороты", "Sabit devir", "固定转速");
            Add("By temperature", "Nach Temperatur", "Selon la température", "Según la temperatura", "In base alla temperatura",
                "По температуре", "Sıcaklığa göre", "按温度");

            // ---------------------------------------------------------------- options
            Add("Gaming layout", "Gaming-Layout", "Disposition gaming", "Diseño gaming", "Layout gaming", "Игровой вид", "Oyun görünümü", "游戏布局");
            Add("Classic layout", "Klassisches Layout", "Disposition classique", "Diseño clásico", "Layout classico", "Классический вид", "Klasik görünüm", "经典布局");
            Add("Profile", "Profil", "Profil", "Perfil", "Profilo", "Профиль", "Profil", "配置");
            Add("Curve profile", "Kurvenprofil", "Profil de courbe", "Perfil de curva", "Profilo curva", "Профиль кривой", "Eğri profili", "曲线配置");
            Add("Choosing a profile switches to the fan curve.", "Die Wahl eines Profils schaltet auf die Lüfterkurve.", "Choisir un profil active la courbe.", "Elegir un perfil activa la curva.", "Scegliere un profilo attiva la curva.", "Выбор профиля включает кривую.", "Profil seçmek eğriyi açar.", "选择配置即启用风扇曲线。");
            Add("Layout", "Layout", "Disposition", "Diseño", "Layout", "Оформление", "Görünüm", "布局");
            Add("Classic Bright", "Classic Bright", "Classique clair", "Clásico claro", "Classico chiaro", "Классика светлая", "Klasik açık", "经典 浅色");
            Add("Classic Dark", "Classic Dark", "Classique sombre", "Clásico oscuro", "Classico scuro", "Классика тёмная", "Klasik koyu", "经典 深色");
            Add("Gaming Blue", "Gaming Blue", "Gaming bleu", "Gaming azul", "Gaming blu", "Игровой синий", "Oyun mavi", "游戏 蓝色");
            Add("Gaming Red", "Gaming Red", "Gaming rouge", "Gaming rojo", "Gaming rosso", "Игровой красный", "Oyun kırmızı", "游戏 红色");
            Add("Fantasy", "Fantasy", "Fantasy", "Fantasía", "Fantasy", "Фэнтези", "Fantastik", "奇幻");
            Add("Curve follows", "Kurve folgt", "La courbe suit", "La curva sigue", "La curva segue", "Кривая по", "Eğri kaynağı", "曲线依据");
            Add("Hottest value (CPU / GPU)", "Heißester Wert (CPU / GPU)", "Valeur la plus chaude (CPU / GPU)", "Valor más alto (CPU / GPU)",
                "Valore più alto (CPU / GPU)", "Самое горячее (CPU / GPU)", "En sıcak değer (CPU / GPU)", "最高温度 (CPU / GPU)");
            Add("Hottest", "Heißester", "Plus chaud", "Más alto", "Più alto", "Макс.", "En sıcak", "最高");
            Add("CPU only", "nur CPU", "CPU uniquement", "Solo CPU", "Solo CPU", "Только CPU", "Yalnızca CPU", "仅 CPU");
            Add("GPU only", "nur GPU", "GPU uniquement", "Solo GPU", "Solo GPU", "Только GPU", "Yalnızca GPU", "仅 GPU");
            Add("Hysteresis", "Hysterese", "Hystérésis", "Histéresis", "Isteresi", "Гистерезис", "Histerezis", "迟滞");
            Add("Emergency maximum from", "Notfall-Maximum ab", "Maximum d'urgence dès", "Máximo de emergencia desde", "Massimo di emergenza da",
                "Аварийный максимум с", "Acil maksimum eşiği", "紧急全速阈值");
            Add("Close → notification area", "Schließen → Infobereich", "Fermer → zone de notification", "Cerrar → área de notificación",
                "Chiudi → area di notifica", "Закрыть → в трей", "Kapat → bildirim alanı", "关闭 → 通知区域");
            Add("Start with Windows", "Mit Windows starten", "Démarrer avec Windows", "Iniciar con Windows", "Avvia con Windows",
                "Запуск с Windows", "Windows ile başlat", "随 Windows 启动");
            Add("Accent", "Akzent", "Couleur", "Color", "Colore", "Цвет", "Renk", "强调色");
            Add("Cyan", "Cyan", "Cyan", "Cian", "Ciano", "Голубой", "Turkuaz", "青色");
            Add("Red", "Rot", "Rouge", "Rojo", "Rosso", "Красный", "Kırmızı", "红色");
            Add("Animations", "Animationen", "Animations", "Animaciones", "Animazioni", "Анимации", "Animasyonlar", "动画");

            // ---------------------------------------------------------------- manual / curve
            Add("Fan speed in percent", "Lüfterdrehzahl in Prozent", "Vitesse du ventilateur en pour cent", "Velocidad del ventilador en porcentaje",
                "Velocità ventola in percentuale", "Скорость вентилятора в процентах", "Yüzde olarak fan hızı", "风扇转速（百分比）");
            Add("Keyboard: type a number + Enter, ↑/↓ in the field = ±1 %.\nOn the slider: ←/→ = ±1 %, PgUp/PgDn = ±5 %.\nAny change here switches to “Manual”.",
                "Tastatur: Zahl tippen + Enter, im Feld ↑/↓ = ±1 %.\nAm Regler: ←/→ = ±1 %, Bild↑/↓ = ±5 %.\nJede Änderung hier schaltet auf „Manuell“.",
                "Clavier : saisir un nombre + Entrée, ↑/↓ dans le champ = ±1 %.\nSur le curseur : ←/→ = ±1 %, Pg.préc/Pg.suiv = ±5 %.\nToute modification ici passe en « Manuel ».",
                "Teclado: escriba un número + Intro, ↑/↓ en el campo = ±1 %.\nEn el control: ←/→ = ±1 %, RePág/AvPág = ±5 %.\nCualquier cambio aquí activa «Manual».",
                "Tastiera: digitare un numero + Invio, ↑/↓ nel campo = ±1 %.\nSul cursore: ←/→ = ±1 %, PagSu/PagGiù = ±5 %.\nOgni modifica qui passa a «Manuale».",
                "Клавиатура: введите число + Enter, ↑/↓ в поле = ±1 %.\nНа ползунке: ←/→ = ±1 %, PgUp/PgDn = ±5 %.\nЛюбое изменение здесь включает «Вручную».",
                "Klavye: sayı yazın + Enter, alanda ↑/↓ = ±1 %.\nKaydırıcıda: ←/→ = ±1 %, PgUp/PgDn = ±5 %.\nBuradaki her değişiklik “Manuel” moda geçer.",
                "键盘：输入数字后按 Enter，在输入框中 ↑/↓ = ±1 %。\n滑块上：←/→ = ±1 %，PgUp/PgDn = ±5 %。\n此处的任何更改都会切换到“手动”。");
            Add("Type percent + Enter\n↑ / ↓  = ±1 %\nShift + ↑ / ↓  = ±5 %",
                "Prozent eintippen + Enter\n↑ / ↓  = ±1 %\nShift + ↑ / ↓  = ±5 %",
                "Saisir le % + Entrée\n↑ / ↓  = ±1 %\nMaj + ↑ / ↓  = ±5 %",
                "Escriba el % + Intro\n↑ / ↓  = ±1 %\nMayús + ↑ / ↓  = ±5 %",
                "Digitare la % + Invio\n↑ / ↓  = ±1 %\nMaiusc + ↑ / ↓  = ±5 %",
                "Введите % + Enter\n↑ / ↓  = ±1 %\nShift + ↑ / ↓  = ±5 %",
                "Yüzde yazın + Enter\n↑ / ↓  = ±1 %\nShift + ↑ / ↓  = ±5 %",
                "输入百分比 + Enter\n↑ / ↓  = ±1 %\nShift + ↑ / ↓  = ±5 %");
            Add("Slider: ← / → = ±1 %,  PgUp / PgDn = ±5 %.\nAny change here switches to MANUAL.",
                "Regler: ← / → = ±1 %,  Bild↑ / Bild↓ = ±5 %.\nJede Änderung hier schaltet auf MANUELL.",
                "Curseur : ← / → = ±1 %,  Pg.préc / Pg.suiv = ±5 %.\nToute modification ici passe en MANUEL.",
                "Control: ← / → = ±1 %,  RePág / AvPág = ±5 %.\nCualquier cambio aquí activa MANUAL.",
                "Cursore: ← / → = ±1 %,  PagSu / PagGiù = ±5 %.\nOgni modifica qui passa a MANUALE.",
                "Ползунок: ← / → = ±1 %,  PgUp / PgDn = ±5 %.\nЛюбое изменение здесь включает ВРУЧНУЮ.",
                "Kaydırıcı: ← / → = ±1 %,  PgUp / PgDn = ±5 %.\nBuradaki her değişiklik MANUEL moda geçer.",
                "滑块：← / → = ±1 %，PgUp / PgDn = ±5 %。\n此处的任何更改都会切换到手动。");
            Add("+ Point", "+ Punkt", "+ Point", "+ Punto", "+ Punto", "+ Точка", "+ Nokta", "+ 点");
            Add("– Point", "– Punkt", "– Point", "– Punto", "– Punto", "– Точка", "– Nokta", "– 点");
            Add("Default", "Standard", "Défaut", "Estándar", "Standard", "Сброс", "Varsayılan", "默认");
            Add("Type values, Enter applies.", "Werte eintippen, Enter übernimmt.", "Saisir les valeurs, Entrée valide.", "Escriba los valores, Intro aplica.",
                "Digitare i valori, Invio conferma.", "Введите значения, Enter применяет.", "Değerleri yazın, Enter uygular.", "输入数值，按 Enter 应用。");
            Add("Mouse: drag a point · double-click = new point · right-click = delete\nKeyboard (click the chart first): ←/→ = °C, ↑/↓ = % (Shift: ±5) · Ctrl+←/→ = select point · Del / Ins",
                "Maus: Punkt ziehen · Doppelklick = neuer Punkt · Rechtsklick = löschen\nTastatur (Diagramm anklicken): ←/→ = °C, ↑/↓ = % (Shift: ±5) · Strg+←/→ = Punkt wählen · Entf / Einfg",
                "Souris : glisser un point · double-clic = nouveau point · clic droit = supprimer\nClavier (cliquer d'abord sur le graphique) : ←/→ = °C, ↑/↓ = % (Maj : ±5) · Ctrl+←/→ = choisir un point · Suppr / Inser",
                "Ratón: arrastrar un punto · doble clic = punto nuevo · clic derecho = eliminar\nTeclado (haga clic antes en el gráfico): ←/→ = °C, ↑/↓ = % (Mayús: ±5) · Ctrl+←/→ = elegir punto · Supr / Insert",
                "Mouse: trascinare un punto · doppio clic = nuovo punto · clic destro = elimina\nTastiera (prima clic sul grafico): ←/→ = °C, ↑/↓ = % (Maiusc: ±5) · Ctrl+←/→ = scegli punto · Canc / Ins",
                "Мышь: перетащить точку · двойной щелчок = новая точка · правый щелчок = удалить\nКлавиатура (сначала щёлкните график): ←/→ = °C, ↑/↓ = % (Shift: ±5) · Ctrl+←/→ = выбор точки · Del / Ins",
                "Fare: noktayı sürükleyin · çift tıklama = yeni nokta · sağ tıklama = sil\nKlavye (önce grafiğe tıklayın): ←/→ = °C, ↑/↓ = % (Shift: ±5) · Ctrl+←/→ = nokta seç · Del / Ins",
                "鼠标：拖动点 · 双击 = 新建点 · 右键 = 删除\n键盘（先单击图表）：←/→ = °C，↑/↓ = %（Shift：±5）· Ctrl+←/→ = 选择点 · Del / Ins");
            Add("Drag · double-click = new · right-click = delete · arrow keys (Shift ±5)",
                "Ziehen · Doppelklick = neu · Rechtsklick = löschen · Pfeiltasten (Shift ±5)",
                "Glisser · double-clic = nouveau · clic droit = supprimer · flèches (Maj ±5)",
                "Arrastrar · doble clic = nuevo · clic derecho = eliminar · flechas (Mayús ±5)",
                "Trascina · doppio clic = nuovo · clic destro = elimina · frecce (Maiusc ±5)",
                "Тянуть · двойной щелчок = новая · правый щелчок = удалить · стрелки (Shift ±5)",
                "Sürükle · çift tıklama = yeni · sağ tıklama = sil · ok tuşları (Shift ±5)",
                "拖动 · 双击 = 新建 · 右键 = 删除 · 方向键（Shift ±5）");
            Add("inactive – choose “Fan curve” above", "inaktiv – oben „Lüfterkurve“ wählen", "inactive – choisir « Courbe du ventilateur » en haut",
                "inactiva – elija «Curva del ventilador» arriba", "inattiva – scegliere «Curva ventola» in alto", "неактивна – выберите «Кривая вентилятора» выше",
                "etkin değil – yukarıdan “Fan eğrisi”ni seçin", "未启用 – 请在上方选择“风扇曲线”");
            Add("Temperature (°C)", "Temperatur (°C)", "Température (°C)", "Temperatura (°C)", "Temperatura (°C)", "Температура (°C)", "Sıcaklık (°C)", "温度 (°C)");
            Add("Please enter a whole number.", "Bitte eine ganze Zahl eingeben.", "Veuillez saisir un nombre entier.", "Introduzca un número entero.",
                "Inserire un numero intero.", "Введите целое число.", "Lütfen bir tam sayı girin.", "请输入整数。");
            Add("Temperature must be between 20 and 100 °C.", "Temperatur muss zwischen 20 und 100 °C liegen.", "La température doit être comprise entre 20 et 100 °C.",
                "La temperatura debe estar entre 20 y 100 °C.", "La temperatura deve essere compresa tra 20 e 100 °C.", "Температура должна быть от 20 до 100 °C.",
                "Sıcaklık 20 ile 100 °C arasında olmalıdır.", "温度必须介于 20 到 100 °C 之间。");
            Add("This temperature is already a curve point.", "Diese Temperatur ist schon ein Kurvenpunkt.", "Cette température est déjà un point de la courbe.",
                "Esta temperatura ya es un punto de la curva.", "Questa temperatura è già un punto della curva.", "Эта температура уже есть на кривой.",
                "Bu sıcaklık zaten bir eğri noktası.", "该温度已是曲线上的点。");
            Add("Speed must be between 0 and 100 %.", "Drehzahl muss zwischen 0 und 100 % liegen.", "La vitesse doit être comprise entre 0 et 100 %.",
                "La velocidad debe estar entre 0 y 100 %.", "La velocità deve essere compresa tra 0 e 100 %.", "Скорость должна быть от 0 до 100 %.",
                "Hız 0 ile 100 % arasında olmalıdır.", "转速必须介于 0 到 100 % 之间。");

            // ---------------------------------------------------------------- monitoring
            Add("Monitoring", "Monitoring", "Surveillance", "Monitorización", "Monitoraggio", "Мониторинг", "İzleme", "监控");
            Add("Last 5 min", "Letzte 5 Min", "5 dernières min", "Últimos 5 min", "Ultimi 5 min", "Последние 5 мин", "Son 5 dk", "最近 5 分钟");
            Add("last 5 minutes", "letzte 5 Minuten", "5 dernières minutes", "últimos 5 minutos", "ultimi 5 minuti", "последние 5 минут", "son 5 dakika", "最近 5 分钟");
            Add("Fan (rpm, right)", "Lüfter (U/min, rechts)", "Ventilateur (tr/min, à droite)", "Ventilador (rpm, derecha)", "Ventola (giri/min, a destra)",
                "Вентилятор (об/мин, справа)", "Fan (dev/dk, sağda)", "风扇（转/分，右轴）");
            Add("now", "jetzt", "actuel", "ahora", "ora", "сейчас", "şimdi", "当前");
            Add("Graphics card asleep (saving power)", "Grafikkarte schläft (spart Strom)", "Carte graphique en veille (économie d'énergie)",
                "Tarjeta gráfica en reposo (ahorro de energía)", "Scheda grafica in sospensione (risparmio energetico)", "Видеокарта спит (экономия энергии)",
                "Ekran kartı uykuda (enerji tasarrufu)", "显卡休眠中（节能）");
            Add("Asleep (power saving)", "Schläft (Stromsparen)", "En veille (économie)", "En reposo (ahorro)", "In sospensione (risparmio)",
                "Спит (экономия)", "Uykuda (tasarruf)", "休眠（节能）");
            Add("Graphics card active", "Grafikkarte aktiv", "Carte graphique active", "Tarjeta gráfica activa", "Scheda grafica attiva",
                "Видеокарта активна", "Ekran kartı etkin", "显卡运行中");
            Add("Mainboard / case", "Mainboard / Gehäuse", "Carte mère / boîtier", "Placa base / carcasa", "Scheda madre / chassis",
                "Материнская плата / корпус", "Anakart / kasa", "主板 / 机身");

            // ---------------------------------------------------------------- status
            Add("View-only mode: on this (untested) model the app does not control the fan.",
                "Nur-Anzeige-Modus: Auf diesem (nicht getesteten) Modell steuert die App den Lüfter nicht.",
                "Mode lecture seule : sur ce modèle (non testé), l'application ne pilote pas le ventilateur.",
                "Modo solo lectura: en este modelo (no probado) la aplicación no controla el ventilador.",
                "Modalità sola visualizzazione: su questo modello (non testato) l'app non controlla la ventola.",
                "Режим только просмотра: на этой (непроверенной) модели приложение не управляет вентилятором.",
                "Yalnızca görüntüleme modu: Bu (test edilmemiş) modelde uygulama fanı kontrol etmez.",
                "仅查看模式：在此（未经测试的）型号上，本应用不控制风扇。");
            Add("View-only mode (untested model)", "Nur-Anzeige-Modus (nicht getestetes Modell)", "Mode lecture seule (modèle non testé)",
                "Modo solo lectura (modelo no probado)", "Sola visualizzazione (modello non testato)", "Только просмотр (непроверенная модель)",
                "Yalnızca görüntüleme (test edilmemiş model)", "仅查看（未测试的型号）");
            Add("Autostart set up: the protected copy in {0} starts when you sign in.",
                "Autostart eingerichtet: startet die geschützte Kopie in {0} bei der Anmeldung.",
                "Démarrage automatique activé : la copie protégée dans {0} démarre à l'ouverture de session.",
                "Inicio automático configurado: la copia protegida en {0} se inicia al iniciar sesión.",
                "Avvio automatico configurato: la copia protetta in {0} si avvia all'accesso.",
                "Автозапуск настроен: защищённая копия в {0} запускается при входе в систему.",
                "Otomatik başlatma ayarlandı: {0} içindeki korumalı kopya oturum açıldığında başlar.",
                "已设置开机自启：登录时启动 {0} 中受保护的副本。");
            Add("Autostart removed.", "Autostart entfernt.", "Démarrage automatique supprimé.", "Inicio automático eliminado.", "Avvio automatico rimosso.",
                "Автозапуск отключён.", "Otomatik başlatma kaldırıldı.", "已取消开机自启。");
            Add("Could not change autostart:", "Autostart konnte nicht geändert werden:", "Impossible de modifier le démarrage automatique :",
                "No se pudo cambiar el inicio automático:", "Impossibile modificare l'avvio automatico:", "Не удалось изменить автозапуск:",
                "Otomatik başlatma değiştirilemedi:", "无法更改开机自启：");
            Add("Error accessing the fan controller:", "Fehler beim Zugriff auf den Lüfter-Controller:", "Erreur d'accès au contrôleur du ventilateur :",
                "Error al acceder al controlador del ventilador:", "Errore di accesso al controller della ventola:", "Ошибка доступа к контроллеру вентилятора:",
                "Fan denetleyicisine erişim hatası:", "访问风扇控制器时出错：");
            Add("⚠ Emergency maximum active: limit of {0} °C reached. The fan runs at maximum until the temperature is 8 °C lower.",
                "⚠ Notfall-Maximum aktiv: Grenze von {0} °C erreicht. Lüfter läuft auf Maximum, bis die Temperatur 8 °C darunter liegt.",
                "⚠ Maximum d'urgence actif : seuil de {0} °C atteint. Le ventilateur tourne au maximum jusqu'à ce que la température baisse de 8 °C.",
                "⚠ Máximo de emergencia activo: se alcanzó el límite de {0} °C. El ventilador funciona al máximo hasta que la temperatura baje 8 °C.",
                "⚠ Massimo di emergenza attivo: raggiunto il limite di {0} °C. La ventola gira al massimo finché la temperatura non scende di 8 °C.",
                "⚠ Аварийный максимум: достигнут порог {0} °C. Вентилятор работает на максимуме, пока температура не снизится на 8 °C.",
                "⚠ Acil durum maksimumu etkin: {0} °C sınırına ulaşıldı. Sıcaklık 8 °C düşene kadar fan maksimumda çalışır.",
                "⚠ 紧急全速已启用：已达到 {0} °C 上限。风扇将以最高转速运行，直到温度降低 8 °C。");
            Add("The fan runs at maximum.", "Lüfter läuft auf Maximum.", "Le ventilateur tourne au maximum.", "El ventilador funciona al máximo.",
                "La ventola gira al massimo.", "Вентилятор работает на максимуме.", "Fan maksimumda çalışıyor.", "风扇以最高转速运行。");
            Add("Manual: fan fixed at {0} %.", "Manuell: Lüfter fest auf {0} %.", "Manuel : ventilateur fixé à {0} %.", "Manual: ventilador fijo al {0} %.",
                "Manuale: ventola fissa al {0} %.", "Вручную: вентилятор на {0} %.", "Manuel: fan sabit {0} %.", "手动：风扇固定为 {0} %。");
            Add("Fan curve: {0} °C → {1} %.", "Lüfterkurve: {0} °C → {1} %.", "Courbe : {0} °C → {1} %.", "Curva: {0} °C → {1} %.",
                "Curva: {0} °C → {1} %.", "Кривая: {0} °C → {1} %.", "Fan eğrisi: {0} °C → {1} %.", "风扇曲线：{0} °C → {1} %。");
            Add("Automatic: the laptop controls the fan (Acer profile, unchanged by this app).",
                "Automatisch: Der Laptop regelt den Lüfter (Acer-Profil, von dieser App unverändert).",
                "Automatique : l'ordinateur pilote le ventilateur (profil Acer, non modifié par cette application).",
                "Automático: el portátil controla el ventilador (perfil de Acer, sin cambios por esta aplicación).",
                "Automatica: il portatile controlla la ventola (profilo Acer, non modificato da questa app).",
                "Авто: ноутбук управляет вентилятором сам (профиль Acer, не изменён приложением).",
                "Otomatik: Fanı dizüstü bilgisayar kontrol ediyor (Acer profili, bu uygulama değiştirmedi).",
                "自动：由笔记本控制风扇（Acer 配置，本应用未作更改）。");
            Add("Automatic: the laptop controls the fan itself.", "Automatisch: Der Laptop regelt den Lüfter selbst.",
                "Automatique : l'ordinateur pilote lui-même le ventilateur.", "Automático: el portátil controla el ventilador por sí mismo.",
                "Automatica: il portatile controlla da solo la ventola.", "Авто: ноутбук сам управляет вентилятором.",
                "Otomatik: Fanı dizüstü bilgisayar kendisi kontrol ediyor.", "自动：由笔记本自行控制风扇。");
            Add("X14 Fan Control keeps running", "X14 Fan Control läuft weiter", "X14 Fan Control reste actif", "X14 Fan Control sigue en ejecución",
                "X14 Fan Control resta in esecuzione", "X14 Fan Control продолжает работать", "X14 Fan Control çalışmaya devam ediyor", "X14 Fan Control 仍在运行");
            Add("Fan control stays active in the notification area. Right-click the icon → Exit.",
                "Die Lüftersteuerung bleibt im Infobereich aktiv. Rechtsklick auf das Symbol → Beenden.",
                "Le contrôle du ventilateur reste actif dans la zone de notification. Clic droit sur l'icône → Quitter.",
                "El control del ventilador sigue activo en el área de notificación. Clic derecho en el icono → Salir.",
                "Il controllo della ventola resta attivo nell'area di notifica. Clic destro sull'icona → Esci.",
                "Управление вентилятором остаётся активным в трее. Правый щелчок по значку → Выход.",
                "Fan kontrolü bildirim alanında etkin kalır. Simgeye sağ tıklayın → Çıkış.",
                "风扇控制将在通知区域中继续运行。右键单击图标 → 退出。");

            // ---------------------------------------------------------------- menu
            Add("File", "Datei", "Fichier", "Archivo", "File", "Файл", "Dosya", "文件");
            Add("Hide to notification area", "In den Infobereich minimieren", "Réduire dans la zone de notification", "Ocultar en el área de notificación",
                "Nascondi nell'area di notifica", "Свернуть в трей", "Bildirim alanına gizle", "隐藏到通知区域");
            Add("Reset curve to default", "Kurve auf Standard zurücksetzen", "Rétablir la courbe par défaut", "Restablecer la curva predeterminada",
                "Ripristina la curva predefinita", "Сбросить кривую", "Eğriyi varsayılana sıfırla", "将曲线恢复为默认");
            Add("View", "Ansicht", "Affichage", "Ver", "Visualizza", "Вид", "Görünüm", "视图");
            Add("Accent colour", "Akzentfarbe", "Couleur d'accent", "Color de acento", "Colore di accento", "Цвет акцента", "Vurgu rengi", "强调色");
            Add("Settings", "Einstellungen", "Paramètres", "Configuración", "Impostazioni", "Настройки", "Ayarlar", "设置");
            Add("Language", "Sprache", "Langue", "Idioma", "Lingua", "Язык", "Dil", "语言");
            Add("Help", "Hilfe", "Aide", "Ayuda", "Aiuto", "Справка", "Yardım", "帮助");
            Add("Project page on GitHub", "Projektseite auf GitHub", "Page du projet sur GitHub", "Página del proyecto en GitHub",
                "Pagina del progetto su GitHub", "Страница проекта на GitHub", "GitHub'daki proje sayfası", "GitHub 项目主页");
            Add("Check for updates", "Nach Updates suchen", "Rechercher des mises à jour", "Buscar actualizaciones", "Cerca aggiornamenti",
                "Проверить обновления", "Güncellemeleri denetle", "检查更新");
            Add("Report a problem", "Problem melden", "Signaler un problème", "Informar de un problema", "Segnala un problema",
                "Сообщить о проблеме", "Sorun bildir", "报告问题");
            Add("About X14 Fan Control", "Über X14 Fan Control", "À propos de X14 Fan Control", "Acerca de X14 Fan Control",
                "Informazioni su X14 Fan Control", "О программе X14 Fan Control", "X14 Fan Control hakkında", "关于 X14 Fan Control");
            Add("Version {0}\n\nFan control and temperature monitor for the Acer Swift X 14 (SFX14-71G).\nFree and open source (MIT License). Not affiliated with Acer.\n\nUse at your own risk.",
                "Version {0}\n\nLüftersteuerung und Temperaturanzeige für das Acer Swift X 14 (SFX14-71G).\nKostenlos und quelloffen (MIT-Lizenz). Keine Verbindung zu Acer.\n\nNutzung auf eigene Gefahr.",
                "Version {0}\n\nContrôle du ventilateur et surveillance des températures pour l'Acer Swift X 14 (SFX14-71G).\nGratuit et open source (licence MIT). Sans lien avec Acer.\n\nUtilisation à vos propres risques.",
                "Versión {0}\n\nControl del ventilador y monitor de temperatura para el Acer Swift X 14 (SFX14-71G).\nGratuito y de código abierto (licencia MIT). Sin relación con Acer.\n\nÚselo bajo su propia responsabilidad.",
                "Versione {0}\n\nControllo della ventola e monitor delle temperature per Acer Swift X 14 (SFX14-71G).\nGratuito e open source (licenza MIT). Non affiliato ad Acer.\n\nUso a proprio rischio.",
                "Версия {0}\n\nУправление вентилятором и мониторинг температуры для Acer Swift X 14 (SFX14-71G).\nБесплатно, с открытым исходным кодом (лицензия MIT). Не связано с Acer.\n\nИспользуйте на свой страх и риск.",
                "Sürüm {0}\n\nAcer Swift X 14 (SFX14-71G) için fan kontrolü ve sıcaklık izleyici.\nÜcretsiz ve açık kaynak (MIT Lisansı). Acer ile bağlantılı değildir.\n\nKullanım riski size aittir.",
                "版本 {0}\n\n适用于 Acer Swift X 14 (SFX14-71G) 的风扇控制与温度监控工具。\n免费开源（MIT 许可证）。与 Acer 无关联。\n\n使用风险自负。");

            // ---------------------------------------------------------------- start-up and errors
            Add("Acer fan control is not available:", "Die Acer-Lüftersteuerung ist nicht verfügbar:", "Le contrôle du ventilateur Acer n'est pas disponible :",
                "El control del ventilador de Acer no está disponible:", "Il controllo della ventola Acer non è disponibile:", "Управление вентилятором Acer недоступно:",
                "Acer fan kontrolü kullanılamıyor:", "Acer 风扇控制不可用：");
            Add("The app must run as administrator.", "Die App muss als Administrator laufen.", "L'application doit être exécutée en tant qu'administrateur.",
                "La aplicación debe ejecutarse como administrador.", "L'app deve essere eseguita come amministratore.", "Приложение должно работать от имени администратора.",
                "Uygulama yönetici olarak çalışmalıdır.", "本应用必须以管理员身份运行。");
            Add("Unexpected error:", "Unerwarteter Fehler:", "Erreur inattendue :", "Error inesperado:", "Errore imprevisto:", "Непредвиденная ошибка:",
                "Beklenmeyen hata:", "意外错误：");
            Add("untested model", "nicht getestetes Modell", "modèle non testé", "modelo no probado", "modello non testato", "непроверенная модель",
                "test edilmemiş model", "未测试的型号");
            Add("(unknown model)", "(unbekanntes Modell)", "(modèle inconnu)", "(modelo desconocido)", "(modello sconosciuto)", "(неизвестная модель)",
                "(bilinmeyen model)", "（未知型号）");
            Add("This device has not been tested: {0}\n\nThe app is built for the Acer Swift X 14 (SFX14-71G). On other models, sensors and fan control may work differently.\n\nThe choice is saved for this model.",
                "Dieses Gerät wurde nicht getestet: {0}\n\nDie App ist für das Acer Swift X 14 (SFX14-71G) gebaut. Auf anderen Modellen können Sensoren und Lüftersteuerung anders funktionieren.\n\nDie Wahl wird für dieses Modell gespeichert.",
                "Cet appareil n'a pas été testé : {0}\n\nL'application est conçue pour l'Acer Swift X 14 (SFX14-71G). Sur d'autres modèles, les capteurs et le contrôle du ventilateur peuvent fonctionner différemment.\n\nLe choix est enregistré pour ce modèle.",
                "Este dispositivo no se ha probado: {0}\n\nLa aplicación está hecha para el Acer Swift X 14 (SFX14-71G). En otros modelos, los sensores y el control del ventilador pueden funcionar de otra manera.\n\nLa elección se guarda para este modelo.",
                "Questo dispositivo non è stato testato: {0}\n\nL'app è realizzata per Acer Swift X 14 (SFX14-71G). Su altri modelli i sensori e il controllo della ventola possono funzionare diversamente.\n\nLa scelta viene salvata per questo modello.",
                "Это устройство не тестировалось: {0}\n\nПриложение создано для Acer Swift X 14 (SFX14-71G). На других моделях датчики и управление вентилятором могут работать иначе.\n\nВыбор сохраняется для этой модели.",
                "Bu cihaz test edilmedi: {0}\n\nUygulama Acer Swift X 14 (SFX14-71G) için yapılmıştır. Diğer modellerde sensörler ve fan kontrolü farklı çalışabilir.\n\nSeçim bu model için kaydedilir.",
                "此设备未经测试：{0}\n\n本应用专为 Acer Swift X 14 (SFX14-71G) 打造。在其他型号上，传感器和风扇控制可能有所不同。\n\n此选择将为该型号保存。");
            Add("Only show values (recommended)", "Nur Werte anzeigen (empfohlen)", "Afficher seulement les valeurs (recommandé)", "Solo mostrar valores (recomendado)",
                "Mostra solo i valori (consigliato)", "Только показывать значения (рекомендуется)", "Yalnızca değerleri göster (önerilen)", "仅显示数值（推荐）");
            Add("Control the fan anyway (at your own risk)", "Lüfter trotzdem steuern (auf eigene Gefahr)", "Piloter quand même le ventilateur (à vos risques)",
                "Controlar el ventilador igualmente (bajo su responsabilidad)", "Controlla comunque la ventola (a proprio rischio)",
                "Всё равно управлять вентилятором (на свой риск)", "Fanı yine de kontrol et (risk size ait)", "仍然控制风扇（风险自负）");
            Add("Could not read the program file.", "Programmdatei konnte nicht gelesen werden.", "Impossible de lire le fichier du programme.",
                "No se pudo leer el archivo del programa.", "Impossibile leggere il file del programma.", "Не удалось прочитать файл программы.",
                "Program dosyası okunamadı.", "无法读取程序文件。");
            Add("The installed copy is running ({0}). Please close it first.", "Die installierte Kopie läuft gerade ({0}). Bitte diese zuerst beenden.",
                "La copie installée est en cours d'exécution ({0}). Veuillez d'abord la fermer.", "La copia instalada se está ejecutando ({0}). Ciérrela primero.",
                "La copia installata è in esecuzione ({0}). Chiuderla prima.", "Установленная копия сейчас запущена ({0}). Сначала закройте её.",
                "Yüklü kopya şu anda çalışıyor ({0}). Lütfen önce kapatın.", "已安装的副本正在运行（{0}）。请先将其关闭。");
            Add("Could not create the task:", "Aufgabe konnte nicht angelegt werden:", "Impossible de créer la tâche :", "No se pudo crear la tarea:",
                "Impossibile creare l'attività:", "Не удалось создать задачу:", "Görev oluşturulamadı:", "无法创建任务：");
            Add("The Acer WMI interface (AcerGamingFunction) was not found.", "Die Acer-WMI-Schnittstelle (AcerGamingFunction) wurde nicht gefunden.",
                "L'interface WMI d'Acer (AcerGamingFunction) est introuvable.", "No se encontró la interfaz WMI de Acer (AcerGamingFunction).",
                "Interfaccia WMI Acer (AcerGamingFunction) non trovata.", "Интерфейс WMI Acer (AcerGamingFunction) не найден.",
                "Acer WMI arayüzü (AcerGamingFunction) bulunamadı.", "未找到 Acer WMI 接口 (AcerGamingFunction)。");
        }
    }
}
