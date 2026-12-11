using BepInEx.Configuration;

namespace AnyGms
{
    public sealed class Cfg
    {
        public ConfigEntry<bool> Enabled, Overlap, OverlapAttacks, EarlyCombos, SpikeStorm, NoStagger, WebDouble, DebugLog;
        public ConfigEntry<float> BreakMax, MinY, MaxY, HandsMax;
        public ConfigEntry<int> WebRepeatMin, WebRepeatMax;
        public ConfigEntry<bool> Orbs, OrbHoming, OrbRing; public ConfigEntry<float> OrbChaseFirst, OrbChaseEvery, OrbChaseLife, OrbChaseSpeed, OrbChaseAccel, OrbChaseDist, OrbChaseAntic, OrbRingChance, OrbRingCooldown, OrbRingSpeed, OrbRingAntic, OrbRingRadius; public ConfigEntry<bool> OrbRingNeedle, OrbSpriteDump, OrbStream; public ConfigEntry<float> OrbStreamChance, OrbStreamCooldown, OrbStreamSpeed, OrbStreamGap, OrbStreamAntic; public ConfigEntry<int> OrbStreamCount; public ConfigEntry<int> OrbRingCount, OrbRingGap;
        public ConfigEntry<bool> LastNoDiag, LastAboveHead; public ConfigEntry<float> LastComboGap; public ConfigEntry<float> NearBossEarly; public ConfigEntry<int> SeriesCountP1; public ConfigEntry<bool> SeriesOverHands, BellWithHands, LastComboOverlap; public ConfigEntry<float> P5SideRubble; public ConfigEntry<bool> DashTrail; public ConfigEntry<float> DashTrailStep, DashTrailCatchUp; public ConfigEntry<int> DashTrailMax; public ConfigEntry<bool> DiagAimed, SpikesNoMercy; public ConfigEntry<float> SeriesCooldownP5;
        public ConfigEntry<float> DiagChance, DiagAngle;
        public ConfigEntry<bool> UseMatrix;
        public ConfigEntry<float> UnstickSpeed, AirY, IntroMax, WebCooldown, ExtraStrandChance;
        public ConfigEntry<float> WebVariantChance, WebTilt, RubbleHalfWidth, RubbleChase, RubbleSweep, RubbleSweepEnd; public ConfigEntry<bool> AirNeedles, AimNeedle; public ConfigEntry<float> AimCooldown; public ConfigEntry<float> NearBoss;
        public ConfigEntry<string> Matrix; public ConfigEntry<float> AimTrackTime, AimTrackSpeed, AimLead; public ConfigEntry<float> DashFakeDelay; public ConfigEntry<float> NeedleFixedDelay; public ConfigEntry<float> PairChance, PairCooldown, PairDelay, PairLead; public ConfigEntry<int> SeriesCount; public ConfigEntry<float> SeriesStep, SeriesCooldown; public ConfigEntry<string> SeriesAngles, SeriesPhases; public ConfigEntry<bool> Bell, BellNeedle, LastAirSwipe; public ConfigEntry<float> LastTurn; public ConfigEntry<string> BellPhases; public ConfigEntry<float> BellRadius, BellCooldown, BellDelay, BellStun; public ConfigEntry<int> BellSilk, LastBusyMax; public ConfigEntry<bool> LastSpikesStay, P5SpikeAll, P5SpikesStay; public ConfigEntry<bool> FightStats, SpikePatterns, SpikesUnbreakable; public ConfigEntry<string> SpikePatternList; public ConfigEntry<float> SpikePatternTime; public ConfigEntry<bool> LastPhaseMode, LastSideRubble, LastSpikeAll; public ConfigEntry<float> LastWaveCooldown; public ConfigEntry<float> LastCenterWidth; public ConfigEntry<float> LastX, LastY; public ConfigEntry<bool> NoStuckInteract; public ConfigEntry<float> ComboGap, WaveChance, WaveCooldown, WaveStep, WaveDelay; public ConfigEntry<float> DashWeightMult;
        public ConfigEntry<float> AirTime;
        public ConfigEntry<float> HpMult, Level, NeedleDelay, SpikeStagger;
        public ConfigEntry<int> Needles, SpikeFloorsMax, RubbleMax;

        public Cfg(ConfigFile f)
        {
            Enabled = f.Bind("General v5", "Enabled", true,
                "Включить Any GMS (усложнённая Мать Шёлка). Применяется со следующего захода на бой.");
            Level = f.Bind("General v5", "Level", 2.0f,
                new ConfigDescription("Уровень сложности: 0 = ванильная, 2 = по умолчанию, 3 = максимум. Все темпы считаются от него.",
                    new AcceptableValueRange<float>(0f, 3f)));
            Needles = f.Bind("Features v5", "Needles", 4,
                new ConfigDescription("Сколько игл на руку (в ваниле 3). Лишние иглы — клоны, создаются при загрузке сцены боя.",
                    new AcceptableValueRange<int>(3, 5)));
            NeedleDelay = f.Bind("Features v5", "NeedleDelay", 0.3f,
                new ConfigDescription("Задержка второй волны игл в горизонтальных залпах (Swipe), сек. Чем меньше, тем плотнее залп.",
                    new AcceptableValueRange<float>(0.15f, 1.0f)));
            OverlapAttacks = f.Bind("Features v5", "OverlapAttacks", true,
                "НАЛОЖЕНИЕ АТАК: следующая атака (паутина, камни, шипы, новая волна игл) стартует, пока иглы ещё в стене или возвращаются.");
            Overlap = f.Bind("Features v5", "Overlap", true,
                "Перекрытие: вторая рука в связке стартует раньше, пока первая ещё не закончила.");
            EarlyCombos = f.Bind("Features v5", "EarlyCombos", true,
                "Тройные связки рук доступны уже со 2-й полоски HP (в ваниле с 3-й).");
            HpMult = f.Bind("Features v5", "HpMult", 5f,
                new ConfigDescription("Множитель HP босса (на старте боя и на каждой новой полоске HP). 5 = бой примерно в 5 раз дольше.",
                    new AcceptableValueRange<float>(1f, 30f)));
            WebDouble = f.Bind("Features v5", "WebDouble", true,
                "Атака с сеткой: второй удар сетки (Double Web) происходит всегда, а не иногда.");
            NoStagger = f.Bind("Features v5", "NoStagger", true,
                "Босса нельзя оглушить (в ваниле ~17 ударов за секунду роняют его на пол и он долго стоит).");
            BreakMax = f.Bind("Features v5", "BreakMax", 5.5f,
                new ConfigDescription("Макс. длительность ванильной паузы при переходе между полосками (босс падает вниз, камнепады). Дольше - пропускается к следующей фазе. 0 = как в ваниле (~13 с).",
                    new AcceptableValueRange<float>(0f, 20f)));
            MinY = f.Bind("Features v5", "MinY", 136f,
                new ConfigDescription("Нижняя граница высоты босса в бою (обычная высота 138.5). Не даёт боссу уходить вниз посреди атак (Drift B / Juke / Attack Prepare). 0 = выключено.",
                    new AcceptableValueRange<float>(0f, 140f)));
            MaxY = f.Bind("Features v5", "MaxY", 142.5f,
                new ConfigDescription("Верхняя граница высоты босса в бою (обычная высота 138.5). Не даёт боссу улетать вверх (в Attack Prepare она поднималась до 152). 0 = выключено.",
                    new AcceptableValueRange<float>(0f, 200f)));
            HandsMax = f.Bind("Features v5", "HandsMax", 2.5f,
                new ConfigDescription("Макс. ожидание рук/игл перед следующей атакой, секунд (страховка от простоя босса на месте). В строгом режиме +1.5 с.",
                    new AcceptableValueRange<float>(1f, 8f)));
            WebRepeatMin = f.Bind("Features v5", "WebRepeatMin", 2,
                new ConfigDescription("Сетка (паутина): минимум ударов за одну атаку. Ваниль: 1, в P3 иногда 2.", new AcceptableValueRange<int>(1, 5)));
            WebRepeatMax = f.Bind("Features v5", "WebRepeatMax", 2,
                new ConfigDescription("Сетка (паутина): максимум ударов за одну атаку. Число выбирается случайно от Min до Max, каждый удар с новым узором, как ванильный второй. 1 = как в ваниле.", new AcceptableValueRange<int>(1, 5)));
            DiagChance = f.Bind("Features v5", "DiagChance", 0.3f, new ConfigDescription("Шанс, что игла-укол (STOMP) летит по диагонали. 0 = выкл.", new AcceptableValueRange<float>(0f, 1f)));
            DiagAngle = f.Bind("Features v5", "DiagAngle", 22f, new ConfigDescription("Угол наклона диагональной иглы, градусы.", new AcceptableValueRange<float>(5f, 45f)));
            DashWeightMult = f.Bind("Features v5", "DashWeightMult", 1.8f, new ConfigDescription("Во сколько раз чаще босс выбирает рывок (DashAttack) среди атак. 1 = ваниль.", new AcceptableValueRange<float>(0.5f, 4f)));
            ComboGap = f.Bind("Features v5", "ComboGap", 0.6f, new ConfigDescription("Окно на уклонение: пауза (с) между концом атаки одного типа и началом атаки другого типа (руки/паутина/камнепад/шипы). 0 = выкл.", new AcceptableValueRange<float>(0f, 3f)));
            WaveChance = f.Bind("Features v5", "WaveChance", 0.5f, new ConfigDescription("Волна игл: шанс (раз в секунду, когда босс свободен и WaveCooldown прошёл), что три иглы упадут цепочкой с интервалом WaveDelay.", new AcceptableValueRange<float>(0f, 1f)));
            WaveCooldown = f.Bind("Features v5", "WaveCooldown", 12f, new ConfigDescription("Волна игл не чаще раза в столько секунд. 0 вместе с WaveChance 0 = выкл.", new AcceptableValueRange<float>(3f, 60f)));
            WaveStep = f.Bind("Features v5", "WaveStep", 6f, new ConfigDescription("Расстояние по X между иглами волны.", new AcceptableValueRange<float>(3f, 12f)));
            WaveDelay = f.Bind("Features v5", "WaveDelay", 0.3f, new ConfigDescription("Интервал (с) между иглами волны.", new AcceptableValueRange<float>(0.1f, 1f)));
            NoStuckInteract = f.Bind("Features v5", "NoStuckInteract", true, "Иглы, торчащие в стене или возвращающиеся, не взаимодействуют с героем: нельзя пого, гарпун не цепляется, нет урона от касания.");
            LastPhaseMode = f.Bind("Features v5", "LastPhaseMode", true, "Фаза 6: босс висит в центре пониже, без рывков/паутины/камней/шипов от диспетчера, между залпами рук — ход мода: одна атака за ход (связка из двух игл, волна или пара).");
            LastX = f.Bind("Features v5", "LastX", 39.5f, new ConfigDescription("Фаза 6: X, где висит босс.", new AcceptableValueRange<float>(30f, 48f)));
            LastY = f.Bind("Features v5", "LastY", 137f, new ConfigDescription("Фаза 6: высота, на которой висит босс (ваниль 138.5; ниже = ближе к полу).", new AcceptableValueRange<float>(134f, 142f)));
            AimTrackTime = f.Bind("Features v5", "AimTrackTime", 0.3f, new ConfigDescription("Прицельная игла: сколько секунд замаха следует за героем (потом цель фиксируется).", new AcceptableValueRange<float>(0.05f, 0.8f)));
            AimTrackSpeed = f.Bind("Features v5", "AimTrackSpeed", 9f, new ConfigDescription("Прицельная игла: скорость слежения по X, ед/с. Меньше скорости бега героя -> рывок в нужный момент уводит от иглы.", new AcceptableValueRange<float>(2f, 30f)));
            AimLead = f.Bind("Features v5", "AimLead", 0f, new ConfigDescription("Прицельная игла: упреждение по скорости героя (с). 0 = нет, игла целится строго в героя.", new AcceptableValueRange<float>(0f, 0.6f)));
            LastSideRubble = f.Bind("Features v5", "LastSideRubble", true, "Фаза 6: постоянный камнепад по бокам арены, свободен только центр.");
            LastCenterWidth = f.Bind("Features v5", "LastCenterWidth", 14f, new ConfigDescription("Фаза 6: ширина свободного центра (X), между боковыми камнепадами.", new AcceptableValueRange<float>(8f, 24f)));
            LastWaveCooldown = f.Bind("Features v5", "LastWaveCooldown", 5f, new ConfigDescription("Фаза 6: пауза между волнами из трёх игл (с).", new AcceptableValueRange<float>(2f, 30f)));
            LastSpikeAll = f.Bind("Features v5", "LastSpikeAll", true, "Фаза 6: шипы покрывают весь пол (все 6 секций), игнорируя SpikeFloorsMax.");
            SeriesOverHands = f.Bind("Features v5", "SeriesOverHands", true, "Фаза 1: серия игл под углами начинается вместе с залпом рук и идёт поверх него, а не ждёт паузы между атаками.");
            BellWithHands = f.Bind("Features v5", "BellWithHands", true, "Колокол звенит вместе с залпом рук: кольцо выгоняет героя от босса, руки бьют туда, куда он уходит. false = как раньше: колокол только в паузе, остальные атаки ждут.");
            P5SideRubble = f.Bind("Features v5", "P5SideRubbleWidth", 0f, new ConfigDescription("Фаза 5: ширина узкого камнепада у каждой стены поверх шипов (единицы). По умолчанию 0 — камнепада в фазе 5 нет: боковой камнепад оставлен изюминкой шестой фазы.", new AcceptableValueRange<float>(0f, 12f)));
            Orbs = f.Bind("Features v5", "Orbs", true, "Шёлковые сферы: медленные светящиеся шары. Ударом их не сбить, только обойти. Фаза 5 — одна сфера летит за героем; фаза 6 — кольцо сфер с проходом.");
            OrbHoming = f.Bind("Features v5", "OrbHoming", true, "Фаза 5: сфера-преследователь, как у Лучезарности. Вспыхивает сбоку от героя, потом летит за ним с заносом: резко повернуть не может, проскакивает мимо и гаснет от пола, стен и потолка.");
            OrbChaseFirst = f.Bind("Features v5", "OrbChaseFirst", 4f, new ConfigDescription("Фаза 5: через сколько секунд после начала фазы появляется первая сфера.", new AcceptableValueRange<float>(0f, 30f)));
            OrbChaseEvery = f.Bind("Features v5", "OrbChaseEvery", 9f, new ConfigDescription("Фаза 5: раз во сколько секунд появляется сфера (одновременно летит только одна).", new AcceptableValueRange<float>(3f, 60f)));
            OrbChaseDist = f.Bind("Features v5", "OrbChaseDist", 5.5f, new ConfigDescription("Фаза 5: на каком расстоянии от героя вспыхивает сфера (сбоку или сверху).", new AcceptableValueRange<float>(3f, 12f)));
            OrbChaseAntic = f.Bind("Features v5", "OrbChaseAntic", 0.6f, new ConfigDescription("Фаза 5: сколько секунд сфера вспыхивает на месте, прежде чем полететь. В это время она не ранит.", new AcceptableValueRange<float>(0.3f, 2f)));
            OrbChaseSpeed = f.Bind("Features v5", "OrbChaseMaxSpeed", 14f, new ConfigDescription("Фаза 5: наибольшая скорость сферы (бег героя около 7–8, рывок около 14).", new AcceptableValueRange<float>(2f, 24f)));
            OrbChaseAccel = f.Bind("Features v5", "OrbChaseSteer", 40f, new ConfigDescription("Фаза 5: разгон сферы в сторону героя. Меньше — сильнее заносит, легче увести в стену или пол.", new AcceptableValueRange<float>(4f, 120f)));
            OrbChaseLife = f.Bind("Features v5", "OrbChaseLife", 3f, new ConfigDescription("Фаза 5: через сколько секунд сфера гаснет сама, если не разбилась о пол или стену.", new AcceptableValueRange<float>(1f, 10f)));
            OrbSpriteDump = f.Bind("Features v5", "OrbSpriteDumpOnce", false, "Служебное: при входе в бой один раз сохранить мелкие картинки сцены босса в BepInEx/anygms_sprites — чтобы выбрать вид для сфер. На бой не влияет.");
            OrbStream = f.Bind("Features v5", "OrbStream", true, "Фаза 6: один из ходов мода — струя сфер: шары света вылетают из босса один за другим по одной линии в героя, быстро, и лопаются о пол и стены.");
            OrbStreamChance = f.Bind("Features v5", "OrbStreamChance", 0.4f, new ConfigDescription("Фаза 6: доля ходов мода, в которые идёт струя сфер.", new AcceptableValueRange<float>(0f, 1f)));
            OrbStreamCooldown = f.Bind("Features v5", "OrbStreamCooldown", 4f, new ConfigDescription("Фаза 6: не чаще чем раз во сколько секунд идёт струя.", new AcceptableValueRange<float>(0f, 60f)));
            OrbStreamCount = f.Bind("Features v5", "OrbStreamCount", 5, new ConfigDescription("Фаза 6: сколько сфер в струе.", new AcceptableValueRange<int>(1, 12)));
            OrbStreamSpeed = f.Bind("Features v5", "OrbStreamSpeed", 15f, new ConfigDescription("Фаза 6: скорость сфер струи (рывок героя около 14).", new AcceptableValueRange<float>(4f, 30f)));
            OrbStreamGap = f.Bind("Features v5", "OrbStreamGap", 0.16f, new ConfigDescription("Фаза 6: пауза между сферами струи, секунд.", new AcceptableValueRange<float>(0.05f, 1f)));
            OrbStreamAntic = f.Bind("Features v5", "OrbStreamAntic", 0.5f, new ConfigDescription("Фаза 6: сколько секунд первая сфера набухает у босса и поворачивается к герою, прежде чем струя полетит.", new AcceptableValueRange<float>(0.2f, 2f)));
            OrbRing = f.Bind("Features v5", "OrbRing", true, "Фаза 6: один из ходов мода — кольцо сфер собирается широким кругом вокруг босса и сходится к нему. В кольце один проход, на него от босса светит луч: встать нужно с той стороны босса.");
            OrbRingRadius = f.Bind("Features v5", "OrbRingRadius", 9f, new ConfigDescription("Фаза 6: на каком расстоянии от босса собирается кольцо.", new AcceptableValueRange<float>(4f, 16f)));
            OrbRingNeedle = f.Bind("Features v5", "OrbRingNeedle", true, "Фаза 6: пока кольцо сходится, на героя падает одна игла сверху — чтобы ход с кольцом давил не слабее хода с иглами.");
            OrbRingChance = f.Bind("Features v5", "OrbRingChance", 0.35f, new ConfigDescription("Фаза 6: доля ходов мода, в которые идёт кольцо сфер (остальные — связка игл, волна, пара).", new AcceptableValueRange<float>(0f, 1f)));
            OrbRingCooldown = f.Bind("Features v5", "OrbRingCooldown", 5f, new ConfigDescription("Фаза 6: не чаще чем раз во сколько секунд идёт кольцо.", new AcceptableValueRange<float>(0f, 60f)));
            OrbRingCount = f.Bind("Features v5", "OrbRingCount", 14, new ConfigDescription("Фаза 6: на сколько мест делится кольцо (сфер будет меньше на размер прохода).", new AcceptableValueRange<int>(6, 24)));
            OrbRingGap = f.Bind("Features v5", "OrbRingGapSize", 3, new ConfigDescription("Фаза 6: сколько мест подряд в кольце пустые — это проход.", new AcceptableValueRange<int>(1, 8)));
            OrbRingSpeed = f.Bind("Features v5", "OrbRingSpeed", 6.5f, new ConfigDescription("Фаза 6: скорость, с которой кольцо сходится к боссу (бег героя около 7–8).", new AcceptableValueRange<float>(2f, 14f)));
            OrbRingAntic = f.Bind("Features v5", "OrbRingAnticTime", 0.8f, new ConfigDescription("Фаза 6: сколько секунд кольцо стоит на месте, прежде чем начать сходиться. В это время сферы не ранят, луч уже показывает проход.", new AcceptableValueRange<float>(0.3f, 2f)));
            LastComboOverlap = f.Bind("Features v5", "LastComboOverlap", true, "Фаза 6: ход мода начинается уже в конце залпа рук, а не после него — связка игл ложится поверх последних ударов рук.");
            DashTrail = f.Bind("Features v5", "DashTrail", true, "Рывок со шлейфом: пока босс летит через арену, иглы по очереди втыкаются сверху вниз вдоль её пути, каждая в место, где она только что пролетела. Есть у каждого рывка. Свои случайные атаки иглами (пара, волна, игла на голову, серия, колокол) мод во время рывка не начинает.");
            DashTrailStep = f.Bind("Features v5", "DashTrailStep", 3.5f, new ConfigDescription("Шлейф рывка: расстояние между соседними иглами (единицы). В промежутках можно стоять.", new AcceptableValueRange<float>(2f, 10f)));
            DashTrailMax = f.Bind("Features v5", "DashTrailMax", 10, new ConfigDescription("Шлейф рывка: не больше стольких игл за один рывок.", new AcceptableValueRange<int>(1, 10)));
            DashTrailCatchUp = f.Bind("Features v5", "DashTrailCatchUp", 1.5f, new ConfigDescription("Шлейф рывка: если игл не хватило (заняты залпом рук), шлейф добирает их по уже пройденному пути ещё столько секунд после рывка.", new AcceptableValueRange<float>(0f, 4f)));
            DashFakeDelay = f.Bind("Features v5", "DashFakeDelay", 0.45f, new ConfigDescription("Фаза 6: вместо рывка (звук замаха остаётся) через столько секунд падает волна игл.", new AcceptableValueRange<float>(0.1f, 1.5f)));
            SpikePatterns = f.Bind("Features v5", "SpikePatterns", true, "Фаза 4: шипы пола идут по чёткому паттерну вместо случайных.");
            SpikePatternList = f.Bind("Features v5", "SpikePatternList", "SSPPSS,PSSSSP,PPPSSS,SSSPPP", "Фаза 4: паттерны шипов, 6 секций пола слева направо: S = шипы, P = пусто. Через запятую.");
            SpikePatternTime = f.Bind("Features v5", "SpikePatternEvery", 7f, new ConfigDescription("Фаза 4: как часто меняется паттерн (с). Новый паттерн запускается, только когда старые шипы ушли.", new AcceptableValueRange<float>(6f, 30f)));
            SpikesUnbreakable = f.Bind("Features v5", "SpikesUnbreakable", true, "Шипы пола не убираются ударами игрока (TINK), только по таймеру.");
            FightStats = f.Bind("Features v5", "FightStats", true, "Статистика боя в лог: каждый полученный удар (фаза, какие атаки активны: H руки/иглы, W паутина, R камни, S шипы), итоги по фазам и по бою.");
            NeedleFixedDelay = f.Bind("Features v5", "NeedleFixedDelay", 0.5f, new ConfigDescription("Фиксированная задержка замаха иглы перед ударом, сек (Antic Pull). Всегда одинаковая, чтобы её можно было выучить.", new AcceptableValueRange<float>(0.25f, 1.2f)));
            PairChance = f.Bind("Features v5", "PairChance", 0.6f, new ConfigDescription("Пара игл: первая падает на героя, вторая чуть позже туда, куда он уходит. Шанс запуска, когда пришло время (0 = выключено).", new AcceptableValueRange<float>(0f, 1f)));
            PairCooldown = f.Bind("Features v5", "PairCooldown", 8f, new ConfigDescription("Пара игл: минимальная пауза между парами (с).", new AcceptableValueRange<float>(3f, 40f)));
            PairDelay = f.Bind("Features v5", "PairDelay", 0.3f, new ConfigDescription("Пара игл: через сколько секунд после первой запускается вторая.", new AcceptableValueRange<float>(0.1f, 1f)));
            PairLead = f.Bind("Features v5", "PairLead", 3.5f, new ConfigDescription("Пара игл: на сколько единиц по X вторая игла опережает героя по ходу его движения.", new AcceptableValueRange<float>(1f, 8f)));
            LastSpikesStay = f.Bind("Features v5", "LastSpikesStay", true, "Фаза 6: вышедшие шипы пола больше не убираются по таймеру (остаются до конца боя).");
            P5SpikeAll = f.Bind("Features v5", "P5SpikeAll", true, "Фаза 5: шипы покрывают весь пол, камнепада нет.");
            P5SpikesStay = f.Bind("Features v5", "P5SpikesStay", true, "Фаза 5: вышедшие шипы не убираются по таймеру (иначе секции уходят через ~8 с и выходят заново).");
            SeriesCount = f.Bind("Features v5", "SeriesCount", 6, new ConfigDescription("Серия прицельных игл: по одной игле точно в героя, каждая под новым углом. Сколько игл в серии (0 = выключено).", new AcceptableValueRange<int>(0, 12)));
            SeriesStep = f.Bind("Features v5", "SeriesStep", 0.6f, new ConfigDescription("Серия игл: пауза между иглами (с).", new AcceptableValueRange<float>(0.3f, 1.5f)));
            SeriesCountP1 = f.Bind("Features v5", "SeriesCountP1", 8, new ConfigDescription("Серия игл в фазе 1: сколько игл в серии (в фазе 5 — SeriesCount).", new AcceptableValueRange<int>(0, 12)));
            SeriesCooldown = f.Bind("Features v5", "SeriesCooldownP1", 9f, new ConfigDescription("Серия игл в фазе 1: пауза между сериями (с), считается от начала серии. До 0.5.70 было 14 от конца серии.", new AcceptableValueRange<float>(5f, 60f)));
            SeriesCooldownP5 = f.Bind("Features v5", "SeriesCooldownP5", 9f, new ConfigDescription("Серия игл в фазе 5: минимальная пауза между сериями (с). В фазе 1 действует SeriesCooldown.", new AcceptableValueRange<float>(3f, 120f)));
            SeriesAngles = f.Bind("Features v5", "SeriesAngles", "-40,-20,0,20,40", "Серия игл: углы наклона по порядку, градусы (0 = строго сверху). Серия идёт по списку туда и обратно.");
            SeriesPhases = f.Bind("Features v5", "SeriesPhases", "1,5", "Серия игл: в каких фазах она есть (через запятую). В фазе 6 её нет никогда.");
            Bell = f.Bind("Features v5", "Bell", true, "Колокол: звонит колокол, от босса расходится кольцо, через BellDelay бьёт волна. Герой внутри кольца (на земле или в воздухе) оглушён и теряет шёлк; за кольцом волна не достаёт.");
            BellRadius = f.Bind("Features v5", "BellRadius", 9f, new ConfigDescription("Колокол: радиус волны от босса (единицы арены; ширина арены 35).", new AcceptableValueRange<float>(4f, 40f)));
            BellPhases = f.Bind("Features v5", "BellPhases", "2,3", "Колокол: в каких фазах он есть (через запятую). В фазе 6 его нет никогда.");
            BellCooldown = f.Bind("Features v5", "BellCooldown", 20f, new ConfigDescription("Колокол: минимальная пауза между ударами (с).", new AcceptableValueRange<float>(8f, 90f)));
            BellDelay = f.Bind("Features v5", "BellWaveDelay", 1.3f, new ConfigDescription("Колокол: сколько секунд от звона до волны (время, чтобы выйти из кольца).", new AcceptableValueRange<float>(0.5f, 2f)));
            BellStun = f.Bind("Features v5", "BellStunSec", 0.5f, new ConfigDescription("Колокол: на сколько секунд оглушён герой, которого задела волна (0 = без оглушения; было 0,8). Колокол звенит вместе с залпом рук, поэтому оглушение короткое.", new AcceptableValueRange<float>(0f, 2f)));
            BellSilk = f.Bind("Features v5", "BellSilkTaken", 9, new ConfigDescription("Колокол: сколько шёлка теряет герой, которого задела волна (9 = одно лечение; до 0.5.64 было 6).", new AcceptableValueRange<int>(0, 18)));
            BellNeedle = f.Bind("Features v5", "BellNeedle", true, "Колокол: сразу после волны на героя летит одна игла.");
            LastBusyMax = f.Bind("Features v5", "LastBusyMax", 2, new ConfigDescription("Фаза 6: при скольких занятых иглах босс всё равно начинает свои атаки руками (иглы мода раньше не давали им начаться). -1 = как раньше.", new AcceptableValueRange<int>(-1, 6)));
            LastAirSwipe = f.Bind("Features v5", "LastAirSwipe", true, "Фаза 6: в связке хода одна из двух игл летит горизонтально на высоте героя (против пого по боссу).");
            LastNoDiag = f.Bind("Features v5", "LastNoDiag", true, "Последний режим: уколы рук не наклоняются (DiagChance в шестой фазе не действует).");
            LastTurn = f.Bind("Features v5", "LastTurnTime", 2f, new ConfigDescription("Фаза 6: сколько секунд длится ход мода между залпами рук босса. За ход — одна атака: связка из двух игл с разных сторон (70%), волна (15%) или пара (15%).", new AcceptableValueRange<float>(1.2f, 8f)));
            LastComboGap = f.Bind("Features v5", "LastComboGap", 0.7f, new ConfigDescription("Последний режим: пауза между двумя иглами одного хода (сверху и горизонтальной).", new AcceptableValueRange<float>(0.3f, 2f)));
            LastAboveHead = f.Bind("Features v5", "LastAboveHead", true, "Последний режим: игла-укол появляется на 5 единиц выше головы героя, где бы он ни висел (в том числе прямо над боссом), а не на постоянной высоте над полом. Без этого игла возникает под высоко висящим героем и улетает вниз.");
            UseMatrix = f.Bind("Features v5", "UseMatrix", true, "Таблица комплексности: включить правила совмещения атак (Matrix).");
            Matrix = f.Bind("Features v5", "Matrix", "H+W,H+S,R+S",
                "Какие виды атак могут идти одновременно (пары через запятую). H = руки/иглы/рывок, W = сеть, R = обломки, S = шипы из пола. Пары, которых нет в списке, босс не совмещает (ждёт). Пример всё разрешить: H+W,H+R,H+S,W+R,W+S,R+S. Пустая строка = ничего не совмещать.");
            UnstickSpeed = f.Bind("Features v5", "UnstickSpeed", 5f, new ConfigDescription("Если босс застрял в углу арены (долго стоит на краю), он плавно едет к игроку с этой скоростью (ед/с). 0 = выкл.", new AcceptableValueRange<float>(0f, 15f)));
            AirY = f.Bind("Features v5", "AirY", 139f, new ConfigDescription("Античиз: герой выше этой высоты (y) дольше AirTime считается «висящим в воздухе». Пол арены ≈134–135.", new AcceptableValueRange<float>(136f, 150f)));
            IntroMax = f.Bind("Features v5", "IntroMax", 6f, new ConfigDescription("Шипы: самое долгое ожидание в «Spike Lift Intro» (в ваниле 5 с; в логе замечено до 15 с). 0 = выкл.", new AcceptableValueRange<float>(0f, 15f)));
            WebCooldown = f.Bind("Features v5", "WebCooldown", 15f, new ConfigDescription("Сеть: минимум секунд после конца сети до следующей (обычный выбор босса; античиз это не касается).", new AcceptableValueRange<float>(0f, 40f)));
            ExtraStrandChance = f.Bind("Features v5", "ExtraStrandChance", 0f, new ConfigDescription("Сеть: шанс, что вместе с одним узором нитей сразу включается второй (больше нитей на экране). 0 = выкл.", new AcceptableValueRange<float>(0f, 1f)));
            AirNeedles = f.Bind("Features v5", "AirNeedles", true, "Античиз: если герой высоко в воздухе, иглы-уколы (STOMP) падают на него с высоты над его головой, а не у пола. Висеть и пого в воздухе больше не безопасно.");
            NearBoss = f.Bind("Features v5", "NearBoss", 9f, new ConfigDescription("Античиз: герой ближе этого расстояния по X к боссу (пого по самому боссу) не считается висящим.", new AcceptableValueRange<float>(3f, 25f)));
            NearBossEarly = f.Bind("Features v5", "NearBossEarly", 3f, new ConfigDescription("Античиз в фазах 1–4: то же, что NearBoss, но уже — честным пого считается только герой прямо над боссом. Кто висит в воздухе дальше этого расстояния по X, получает иглу на голову (AimNeedle) и уколы выше головы (AirNeedles). В фазах 5–6 (весь пол в шипах) действует NearBoss.", new AcceptableValueRange<float>(0f, 30f)));
            DiagAimed = f.Bind("Features v5", "DiagAimed", true, "Косой укол рук (DiagChance) попадает в ту же точку, что и прямой: точка появления иглы сдвигается под наклон. false = как раньше: игла только поворачивается и втыкается в 3–4 единицах от цели.");
            SpikesNoMercy = f.Bind("Features v5", "SpikesNoMercy", false, "Фазы 5–6: секция шипов НЕ убирается, даже когда герой на неё напоролся (в игре она после удара прячется на пару секунд). По умолчанию выключено: без этой передышки упавший на шипы получает удар за ударом.");
            AimNeedle = f.Bind("Features v5", "AimNeedle", true, "Античиз: герой висит в воздухе далеко от босса (AirY, NearBoss, AirTime) — одна свободная игла падает ему прямо на голову (обычный замах-телеграф).");
            AimCooldown = f.Bind("Features v5", "AimCooldown", 2.5f, new ConfigDescription("Прицельная игла: не чаще раза в столько секунд.", new AcceptableValueRange<float>(0.5f, 20f)));
            WebVariantChance = f.Bind("Features v5", "WebVariantChance", 0.8f, new ConfigDescription("Сеть: шанс нового узора. Нити ванильного узора перемешиваются между своими местами, часть опускается низко к полу, часть наклоняется. Телеграф тот же. 0 = только ваниль.", new AcceptableValueRange<float>(0f, 1f)));
            WebTilt = f.Bind("Features v5", "WebTilt", 20f, new ConfigDescription("Сеть: максимальный наклон нити в новом узоре, градусы.", new AcceptableValueRange<float>(0f, 45f)));
            RubbleHalfWidth = f.Bind("Features v5", "RubbleHalfWidth", 1.8f, new ConfigDescription("Камнепад: полуширина столба камней (ваниль ±6.5 = треть арены). 1.8 ≈ 1/10 арены. 0 = как в ваниле.", new AcceptableValueRange<float>(0f, 6.5f)));
            RubbleChase = f.Bind("Features v5", "RubbleChase", 4.5f, new ConfigDescription("Камнепад: скорость, с которой столб едет за героем (ед/с; бег героя заметно быстрее). 0 = стоит на месте.", new AcceptableValueRange<float>(0f, 12f)));
            RubbleSweep = f.Bind("Features v5", "RubbleSweep", 6f, new ConfigDescription("Камнепад как у Лучезарности: узкий столб идёт с края арены к другому краю с этой скоростью (ед/с). L идёт вправо, R влево, M с случайной стороны; телеграф стоит на стартовом краю. 0 = вместо этого столб ездит за героем (RubbleChase).", new AcceptableValueRange<float>(0f, 14f)));
            RubbleSweepEnd = f.Bind("Features v5", "RubbleSweepEnd", 0.35f, new ConfigDescription("Какую долю арены проходит столб (1 = до самого края). Меньше 1 оставляет безопасную зону в конце, чтобы игрока не прижало к стене.", new AcceptableValueRange<float>(0.3f, 1f)));
            AirTime = f.Bind("Features v5", "AirTime", 1.0f, new ConfigDescription("Сколько секунд герой должен пробыть в воздухе, чтобы босс отреагировал.", new AcceptableValueRange<float>(0.3f, 6f)));
            SpikeStorm = f.Bind("Features v5", "SpikeStorm", true,
                "Последняя фаза: шипы из пола поднимаются почти постоянно (секции пола добавляются волнами, у каждой остаётся ванильный замах).");
            RubbleMax = f.Bind("Features v5", "RubbleMaxCount", 1,
                new ConfigDescription("Сколько камнепадов (Rubble Field L/M/R) может быть активно одновременно. Босс не запускает новый камнепад, пока занято столько полей. 3 = как в ваниле/без ограничения.",
                    new AcceptableValueRange<int>(1, 3)));
            SpikeFloorsMax = f.Bind("Features v5", "SpikeFloorsMax", 5,
                new ConfigDescription("Сколько из 6 секций пола могут быть заняты шипами одновременно в последней фазе (6 = пол может быть закрыт целиком).",
                    new AcceptableValueRange<int>(1, 6)));
            SpikeStagger = f.Bind("Features v5", "SpikeStagger", 0.25f,
                new ConfigDescription("Минимальный интервал между стартами новых секций шипов, сек (чтобы замахи не совпадали).",
                    new AcceptableValueRange<float>(0.35f, 3f)));
            DebugLog = f.Bind("General v5", "DebugLog", true, "Подробный лог правок и наложения (для отладки).");
        }
    }
}
