# Проверка каталога 0.1.13 Alpha • People Playground 1.28.81

Тест в отдельной копии без звука. Для каждого доступного предмета тест создаёт объект, вызывает одиночную активацию первого физического компонента и воспроизводит отправленные пакеты на копии в том же процессе. Через несколько кадров сравнивает имена видимых спрайтов и признаки эмиссии частиц. Компоненты Use перечислены для сигнатуры с ActivationPropagation. Учитываются и скрытые предметы.

Из 305 записей совпали 279, различались 12. Для 11 сравнение не завершилось, включая уничтожаемые предметы. Два устаревших предмета вызвали ошибки игры. Один предмет заблокирован. В отдельной проверке при повторном получении снимка мира у гостя сохранились все 18 соединений. Сверены вариант следа взрыва, цвет крепления и три вида пружин. После выхода гостя в меню Steam остался доступен.

Проверка одного кадра не подтверждает совпадение всех действий, цвета, звука, материалов, частиц во времени и физики. Случайные следы и остаточные частицы других тестов могут повлиять на результат. Для сетевой задержки и выхода через Quit нужна отдельная проверка с двумя клиентами Steam.

## Различия

Car, Ceiling Turret, Floodlight, Gorse, Gorse Blood Flask, Grenade Launcher, Hammer, Hovercar, Human, I-Beam, Industrial Generator, Revolver

## Все предметы

|Предмет|Результат|Каталог|Спрайты|Системы частиц|Обработчики Use кроме PhysicalBehaviour|
|---|---|---|---:|---:|---|
|1000kg Weight|Совпало|Обычный|1|0||
|9mm Pistol|Совпало|Обычный|2|0|FirearmBehaviour|
|Accelerator|Совпало|Обычный|1|8||
|Accumulator|Совпало|Обычный|1|2|GeneratorBehaviour|
|Acid Syringe|Совпало|Обычный|1|0|AcidSyringe|
|Activation Fuse|Совпало|Обычный|1|0|UseEventTrigger|
|Activation Toggle|Совпало|Обычный|3|0||
|Activation Transformer|Совпало|Обычный|1|0||
|Activator Electrode|Совпало|Обычный|13|0|ActivatorElectrodeBehaviour|
|Adhesive Coupler|Совпало|Обычный|3|0|AdhesiveCouplerBehaviour|
|Adrenaline Syringe|Совпало|Обычный|1|0|AdrenalineSyringe|
|AK-47|Совпало|Обычный|3|0|FirearmBehaviour|
|Anchor|Совпало|Обычный|1|0||
|Android|Совпало|Обычный|14|0|GripBehaviour|
|Archelix Caster|Совпало|Обычный|1|3|ArchelixCasterBehaviour|
|Assault Rifle|Совпало|Обычный|3|0|FirearmBehaviour|
|Atom Bomb|Нет сравнения|Обычный|2|0|AtomBombBehaviour|
|Axe|Совпало|Обычный|2|0||
|Balloon|Нет сравнения|Обычный|1|2||
|Baseball Bat|Совпало|Обычный|1|0||
|Battery|Совпало|Обычный|1|1|GeneratorBehaviour|
|Bazooka|Совпало|Обычный|1|8|UseEventTrigger, RocketLauncherBehaviour|
|Beam Repeater|Совпало|Обычный|3|6|BeamRepeaterBehaviour|
|Beam Rifle|Совпало|Обычный|3|5|BeamformerBehaviour|
|Bell|Совпало|Обычный|2|0|UniversalBellBehaviour|
|Bell A4|Совпало|Скрытый|1|0|BellBehaviour|
|Bell B4|Совпало|Скрытый|1|0|BellBehaviour|
|Bell C4|Совпало|Скрытый|1|0|BellBehaviour|
|Bell C5|Совпало|Скрытый|1|0|BellBehaviour|
|Bell D4|Совпало|Скрытый|1|0|BellBehaviour|
|Bell E4|Совпало|Скрытый|1|0|BellBehaviour|
|Bell F4|Совпало|Скрытый|1|0|BellBehaviour|
|Bell G4|Совпало|Скрытый|1|0|BellBehaviour|
|BG Signal Converter|Совпало|Обычный|1|0|SignalConverterBehaviour|
|Bicycle|Совпало|Обычный|8|0|EBikeBehaviour|
|Blaster|Совпало|Обычный|6|2|BlasterBehaviour|
|Blaster Rifle|Совпало|Обычный|8|2|BlasterBehaviour|
|Blood Flask|Совпало|Обычный|2|0||
|Blood Tank|Совпало|Обычный|2|3|BloodTankBehaviour|
|Blue cathode light|Совпало|Скрытый|3|0|GlowtubeBehaviour|
|Blue LED Bulb|Совпало|Скрытый|4|0|LEDBulbBehaviour|
|Boat Motor|Совпало|Обычный|3|0|BoatMotorBehaviour|
|Bone Eating Syringe|Совпало|Обычный|1|0|BoneEatingPoisonSyringe|
|Bottle|Совпало|Обычный|2|0||
|Bowling Ball|Совпало|Обычный|1|0||
|Bowling Pin|Совпало|Обычный|1|0||
|BR Signal Converter|Совпало|Обычный|1|0|SignalConverterBehaviour|
|Brick|Совпало|Обычный|1|0||
|Brick Cube|Совпало|Обычный|1|0||
|Brick Wall|Совпало|Обычный|1|0||
|Bulletproof Sheet|Совпало|Обычный|1|0||
|Bus|Совпало|Обычный|13|0|CarBehaviour|
|Bus Chair|Совпало|Обычный|1|0||
|Button|Совпало|Обычный|3|0||
|Buzzer|Совпало|Обычный|2|0|BuzzerBehaviour|
|Capacitor Attachment|Совпало|Обычный|1|0|BatteryAttachmentBehaviour|
|Car|Различия|Обычный|58|17|VehicleBehaviour, CarHornBehaviour, SingleFloodlightBehaviour, ExplosiveBehaviour|
|Cardiopulmonary Bypass Machine|Совпало|Обычный|11|0|CardiopulmonaryBypassMachineBehaviour|
|Cathode light|Совпало|Обычный|3|0|CathodeLightBehaviour|
|Ceiling Turret|Различия|Обычный|4|0|FirearmBehaviour|
|Centrifuge|Совпало|Обычный|10|0|CentrifugeBehaviour|
|Chainsaw|Совпало|Обычный|2|3|ChainsawBehaviour|
|Clamp|Совпало|Обычный|2|0||
|Coagulation Syringe|Совпало|Обычный|1|0|CoagulationSyringe|
|Cobblestone Wall|Совпало|Обычный|1|0||
|Concrete slab|Совпало|Обычный|1|0||
|Container Wagon|Совпало|Обычный|5|0||
|Conveyor Belt|Совпало|Обычный|6|0|ConveyorBeltBehaviour|
|Cooling Element|Совпало|Обычный|3|0|HeatingElementBehaviour|
|Counter|Совпало|Обычный|3|0|CounterBehaviour|
|Crate|Совпало|Обычный|1|0||
|Crossbow|Совпало|Обычный|2|1|ProjectileLauncherBehaviour, CrossbowBehaviour|
|Crossbow Bolt|Совпало|Обычный|1|1||
|Crystal|Совпало|Обычный|1|0||
|Dampening Box|Совпало|Обычный|3|1|HoverboxBehaviour|
|De staf van Sinterklaas|Совпало|Обычный|1|0||
|Death Syringe|Совпало|Обычный|1|0|DeathSyringe|
|Decimator|Нет сравнения|Обычный|2|2|DecimatorBehaviour|
|Decoupler|Совпало|Обычный|2|4|UseEventTrigger|
|Defibrillator|Совпало|Обычный|3|0|DefibrillatorBehaviour|
|Detached 120mm Cannon|Совпало|Обычный|1|8|MachineGunBehaviour, UseEventTrigger|
|Detached 30mm HEAT Cannon|Совпало|Обычный|1|7|MachineGunBehaviour|
|Detached Beam Cannon|Совпало|Обычный|2|0|BeamCannonBehaviour|
|Detached Laser Cannon|Совпало|Обычный|1|6|BlasterBehaviour|
|Detached Ray Cannon|Совпало|Обычный|2|6|RayCannonBehaviour|
|Detector|Совпало|Обычный|2|0|DetectorBehaviour|
|Disassembler|Совпало|Обычный|1|4|GenericScifiWeapon40Behaviour|
|Dynamite|Нет сравнения|Обычный|1|0|ExplosiveBehaviour|
|Electricity Transformer|Совпало|Обычный|1|0|ElectricityTransformerBehaviour|
|Electromagnet|Совпало|Обычный|1|1|MagnetBehaviour|
|EMP Generator|Совпало|Обычный|2|0|EMPBehaviour|
|Empty Syringe|Совпало|Обычный|1|0|EmptySyringe|
|Energy Sword|Совпало|Обычный|7|10|EnergySwordBehaviour|
|Energy Vessel Explosive|Нет сравнения|Обычный|2|0|SeismicChargeBehaviour|
|Excalibur|Совпало|Обычный|5|2|ExcaliburBehaviour|
|Explosive Rounds Attachment|Совпало|Обычный|1|0|ExplosiveAttachmentBehaviour|
|Fan|Совпало|Обычный|3|0|FanBehaviour|
|Fire Detector|Совпало|Обычный|2|0|DetectorBehaviour|
|Fire Extinguisher|Совпало|Обычный|2|0||
|Fireproofing Syringe|Совпало|Обычный|1|0|FireproofSyringe|
|Fireworks|Совпало|Обычный|2|1|FireworksBehaviour|
|Flamethrower|Совпало|Обычный|1|0||
|Flashlight|Совпало|Обычный|2|0|SingleFloodlightBehaviour|
|Flashlight Attachment|Совпало|Обычный|3|0|FlashlightAttachmentBehaviour|
|Flask|Совпало|Обычный|2|0||
|Flintlock Pistol|Совпало|Обычный|2|1|FirearmBehaviour, UseEventTrigger|
|Floodlight|Различия|Обычный|3|0|SingleFloodlightBehaviour|
|Fluorescent Lamp|Совпало|Обычный|4|0|SingleFloodlightBehaviour|
|Freeze Syringe|Совпало|Обычный|1|0|FreezeSyringe|
|Freezeray|Совпало|Обычный|10|6||
|Fusion Bomb|Нет сравнения|Обычный|4|0|AtomBombBehaviour|
|G1 Submachine Gun|Совпало|Обычный|1|0|FirearmBehaviour|
|Gate|Совпало|Обычный|4|0||
|Gatling Turret|Совпало|Обычный|11|0|FirearmBehaviour|
|Gear 128|Совпало|Скрытый|1|0||
|Gear 256|Совпало|Скрытый|1|0||
|Gear 32|Совпало|Скрытый|1|0||
|Gear 64|Совпало|Скрытый|1|0||
|General Purpose Bomb|Нет сравнения|Обычный|1|0|ExplosiveBehaviour|
|Generator|Совпало|Обычный|1|3|GeneratorBehaviour|
|Giant Wooden Bowl|Совпало|Обычный|1|0||
|Glass Pane|Нет сравнения|Обычный|1|0||
|Gorse|Различия|Обычный|9|1||
|Gorse Blood Flask|Различия|Обычный|2|0||
|Green cathode light|Совпало|Скрытый|3|0|GlowtubeBehaviour|
|Green LED Bulb|Совпало|Скрытый|4|0|LEDBulbBehaviour|
|Grenade Launcher|Различия|Обычный|1|8|ProjectileLauncherBehaviour|
|Gyroscope Stabiliser|Совпало|Обычный|2|0|GyrostabiliserBehaviour|
|Hammer|Различия|Обычный|1|0||
|Handcannon|Совпало|Обычный|2|0|FirearmBehaviour|
|Handgrenade|Совпало|Обычный|3|0|ExplosiveBehaviour, UseEventTrigger|
|Heart Monitor|Совпало|Обычный|1|0|HeartMonitorBehaviour|
|Heating Element|Совпало|Обычный|3|0|HeatingElementBehaviour|
|Heatray|Совпало|Обычный|12|6||
|Holographic Display|Совпало|Обычный|3|0|DisplayBehaviour|
|Hover Thruster|Совпало|Обычный|3|1|HoverThrusterBehaviour|
|Hovercar|Различия|Обычный|33|1|HovercarBehaviour|
|Human|Различия|Обычный|14|1|GripBehaviour|
|I-Beam|Различия|Обычный|1|0||
|Immobility Field|Совпало|Обычный|3|1|ImmobilityFieldBehaviour|
|Incendiary Rounds Attachment|Совпало|Обычный|1|0|IncendiaryAttachmentBehaviour, ExplosiveBehaviour|
|Industrial Generator|Различия|Обычный|1|1|GeneratorBehaviour|
|Industrial Gyrostabiliser|Совпало|Обычный|2|0|IndustrialGyrostabiliserBehaviour|
|Industrial Piston|Совпало|Обычный|2|0|PistonBehaviour|
|Infrared Thermometer|Совпало|Обычный|1|0|InfraredThermometer|
|Insulator|Совпало|Обычный|1|0||
|Ion Cannon|Совпало|Обычный|2|7|ProjectileLauncherBehaviour|
|Ion Thruster|Совпало|Обычный|1|4|IonThrusterBehaviour|
|Jet Engine|Совпало|Обычный|4|0|JetEngineBehaviour|
|Jukebox|Совпало|Обычный|2|0|JukeboxBehaviour|
|Key Trigger|Совпало|Обычный|2|0||
|Knife|Совпало|Обычный|1|0||
|Knockout Syringe|Совпало|Обычный|1|0|KnockoutSyringe|
|Lagbox|Совпало|Обычный|2|0|LagboxBehaviour|
|Lance|Совпало|Обычный|1|0||
|Landmine|Совпало|Обычный|1|0|ExplosiveBehaviour|
|Large Bush|Совпало|Обычный|31|4||
|Laser Attachment|Совпало|Обычный|1|2|LaserBehaviour, ScopeAttachmentBehaviour|
|Laser Pointer|Совпало|Обычный|1|2|LaserBehaviour|
|Laser Receiver|Совпало|Обычный|2|0||
|Laser sentry turret|Совпало|Обычный|4|2|LaserTurretBehaviour|
|Launch Platform|Совпало|Обычный|2|0|AerialFaithPlateBehaviour|
|LED Bulb|Совпало|Обычный|4|0|LEDBulbBehaviour|
|Life Detector|Совпало|Обычный|2|0|DetectorBehaviour|
|Life Syringe|Совпало|Обычный|1|0|LifeSyringe|
|Light Machine Gun|Совпало|Обычный|2|0|FirearmBehaviour|
|Lightbulb|Совпало|Обычный|4|6|BulbBehaviour|
|Liquid Canister|Совпало|Обычный|1|0||
|Liquid Duplicator|Совпало|Обычный|3|0|LiquidDuplicatorBehaviour|
|Liquid Level Detector|Ошибка игры|Скрытый|5|0||
|Liquid Outlet|Совпало|Обычный|1|3||
|Liquid Pressuriser|Совпало|Обычный|2|0|LiquidPumpBehaviour|
|Liquid Valve|Совпало|Обычный|3|0|ValveBehaviour|
|Liquidentifier|Совпало|Обычный|8|0|LiquidentifierBehaviour|
|Machine Blaster|Совпало|Обычный|8|2|BlasterBehaviour|
|Machine Gun|Совпало|Обычный|2|7|MachineGunBehaviour|
|Magnum Revolver|Совпало|Обычный|2|0|FirearmBehaviour, UseEventTrigger|
|Mending Syringe|Совпало|Обычный|1|0|MendingSyringe|
|Metal Cube|Совпало|Обычный|1|0||
|Metal Detector|Совпало|Обычный|2|0|DetectorBehaviour|
|Metal Pole|Совпало|Обычный|1|0||
|Metal Pyramid|Совпало|Обычный|1|0||
|Metal Semicircle|Совпало|Обычный|1|0||
|Metal Wheel|Совпало|Обычный|1|0||
|Metronome|Совпало|Обычный|2|0|MetronomeBehaviour|
|Mini Thruster|Совпало|Обычный|1|2|ThrusterbedBehaviour|
|Minigun|Совпало|Обычный|1|0|FirearmBehaviour, MinigunBehaviour|
|Mirror|Совпало|Обычный|1|0||
|Missile Launcher|Совпало|Обычный|2|3|ProjectileLauncherBehaviour, UseEventTrigger|
|Motion Detector|Совпало|Обычный|2|0|DetectorBehaviour|
|Motorised Wheel|Совпало|Обычный|2|0|CarBehaviour|
|Naval Mine|Нет сравнения|Обычный|4|0|ExplosiveBehaviour|
|Nitroglycerine Flask|Совпало|Обычный|2|0||
|Normal Sized Gun|Заблокирован|Обычный|1|0|ProjectileLauncherBehaviour|
|Office Chair|Совпало|Обычный|4|0||
|Office Computer|Совпало|Обычный|2|0||
|Office Keyboard|Совпало|Обычный|1|1|UseEventTrigger|
|Office Monitor|Совпало|Обычный|4|0||
|Office Table|Совпало|Обычный|3|0||
|Oil Flask|Совпало|Обычный|2|0||
|Old Car|Совпало|Скрытый|10|1|CarBehaviour, ExplosiveBehaviour|
|Old Mini Thruster|Совпало|Скрытый|1|2|ThrusterbedBehaviour|
|Old Tank|Ошибка игры|Скрытый|12|0|CarBehaviour, TankBarrelBehaviour|
|Old Thruster|Совпало|Скрытый|1|2|ThrusterbedBehaviour|
|Old Thrusterbed|Совпало|Скрытый|1|2|ThrusterbedBehaviour|
|Painkiller Syringe|Совпало|Обычный|1|0|PainKillerSyringe|
|Particle Projector|Совпало|Обычный|2|6|ParticleMachineBehaviour|
|Physics Gun|Совпало|Обычный|3|3||
|Pine Tree|Совпало|Обычный|99|35||
|Pink Explosive|Нет сравнения|Обычный|1|0|ExplosiveBehaviour|
|Pink Syringe|Совпало|Обычный|1|0|PinkSyringe|
|Pistol|Совпало|Обычный|2|0|FirearmBehaviour|
|Piston|Совпало|Обычный|2|0|PistonBehaviour|
|Plank|Совпало|Обычный|1|0||
|Plastic Barrel|Совпало|Обычный|1|0||
|Plastic Explosive|Нет сравнения|Обычный|1|0|ExplosiveBehaviour|
|Plate|Совпало|Обычный|1|0||
|Pointer|Совпало|Обычный|3|0|PointerBehaviour|
|Power Gauge|Совпало|Обычный|2|0||
|Power Hammer|Совпало|Обычный|11|0||
|Pressure Valve|Совпало|Обычный|3|0|LiquidPressureValveBehaviour|
|Propeller|Совпало|Обычный|3|0|FanBehaviour|
|Pulse Drum|Совпало|Обычный|2|1|PulseDrumBehaviour, UseEventTrigger|
|Pumpkin|Совпало|Обычный|2|0||
|Purple cathode light|Совпало|Скрытый|3|0|GlowtubeBehaviour|
|Radio|Совпало|Обычный|2|0|TransmitterBehaviour|
|Railgun|Совпало|Обычный|12|4|RailgunBehaviour|
|Ramp|Совпало|Обычный|1|0||
|Reconstructor|Совпало|Обычный|1|0|HealthGunBehaviour|
|Red Barrel|Совпало|Обычный|1|0|ExplosiveBehaviour|
|Red cathode light|Совпало|Скрытый|3|0|GlowtubeBehaviour|
|Red LED Bulb|Совпало|Скрытый|4|0|LEDBulbBehaviour|
|Resistor|Совпало|Обычный|2|0||
|Resizable Housing|Совпало|Обычный|1|0||
|Revolver|Различия|Обычный|2|0|FirearmBehaviour, UseEventTrigger|
|RG Signal Converter|Совпало|Обычный|1|0|SignalConverterBehaviour|
|Rifle|Совпало|Обычный|2|0|FirearmBehaviour|
|Rigidifier|Совпало|Обычный|1|0|FreezeGunBehaviour|
|Rocket Launcher|Совпало|Обычный|1|3|RocketLauncherBehaviour, UseEventTrigger|
|Rod|Совпало|Обычный|1|0||
|Rotor|Совпало|Обычный|3|0|RotorBehaviour|
|Scherbenwerfer|Совпало|Обычный|2|0|ProjectileLauncherBehaviour|
|Scope Attachment|Совпало|Обычный|1|0|ScopeAttachmentBehaviour|
|Sentry Turret|Совпало|Обычный|4|0|FirearmBehaviour|
|Servo|Совпало|Обычный|4|0|MotorisedHingeBehaviour|
|Shock Detector|Совпало|Обычный|1|0||
|Shotgun|Совпало|Обычный|3|0|FirearmBehaviour|
|Signal Flare|Совпало|Обычный|2|4|FlareBehaviour|
|Signal Light|Совпало|Обычный|3|0|SignalLightModeBehaviour|
|Siren|Совпало|Обычный|1|0|SirenBehaviour|
|Slider|Совпало|Обычный|2|0||
|Small Boulder|Совпало|Обычный|1|0||
|Small Bush|Совпало|Обычный|10|1||
|Small Button|Совпало|Обычный|3|0||
|Small I-Beam|Совпало|Обычный|1|0||
|Sniper Rifle|Совпало|Обычный|3|0|FirearmBehaviour|
|Soap|Совпало|Обычный|1|0||
|Soviet Submachine Gun|Совпало|Обычный|2|0|FirearmBehaviour|
|Spear|Совпало|Обычный|1|0||
|Speedometer|Совпало|Обычный|2|0|SpeedometerBehaviour|
|Spike|Совпало|Обычный|1|0||
|Spike Grenade|Совпало|Обычный|2|0|SpikeGrenadeBehaviour|
|Spike Rifle|Совпало|Обычный|5|0|ProjectileLauncherBehaviour|
|Spot Light|Совпало|Обычный|4|0|SingleFloodlightBehaviour|
|Stick|Совпало|Обычный|1|0||
|Sticky Grenade|Совпало|Обычный|2|0|ExplosiveBehaviour|
|Stielhandgranate|Совпало|Обычный|3|0|ExplosiveBehaviour|
|Stone Brick|Совпало|Обычный|1|0||
|Stone Brick Wall|Совпало|Обычный|1|0||
|Stormbaan|Совпало|Обычный|1|6||
|Structural Pillar|Совпало|Обычный|1|0||
|Stunner|Совпало|Обычный|1|0|ProjectileLauncherBehaviour|
|Submachine Gun|Совпало|Обычный|2|0|FirearmBehaviour|
|Sword|Совпало|Обычный|1|0||
|Tall Tree|Совпало|Обычный|63|8||
|Tank|Совпало|Обычный|15|2|CarBehaviour, TankBarrelBehaviour, ExplosiveBehaviour|
|Television|Совпало|Обычный|4|2|TelevisionBehaviour|
|Tempered Glass Pane|Совпало|Обычный|1|0||
|Tesla Coil|Совпало|Обычный|1|0||
|Text Display|Совпало|Обычный|2|0|DisplayBehaviour|
|Thermometer|Совпало|Обычный|2|0|ThermometerBehaviour|
|Thruster|Совпало|Обычный|1|2|ThrusterbedBehaviour|
|Thrusterbed|Совпало|Обычный|1|2|ThrusterbedBehaviour|
|Timed Gate|Совпало|Обычный|4|0|TimedGateBehaviour|
|Toggleable Mirror|Совпало|Обычный|1|0||
|Torch|Совпало|Обычный|1|2||
|Truck|Совпало|Обычный|13|1|CarBehaviour, UseBubbler, TruckDoorBehaviour, ExplosiveBehaviour|
|Ultra Strength Syringe|Совпало|Обычный|1|0|UltraStrengthSyringe|
|Vase|Совпало|Обычный|1|0||
|Water Breathing Syringe|Совпало|Обычный|1|0|WaterBreathingSyringe|
|Water Detector|Совпало|Скрытый|2|0|DetectorBehaviour|
|Wheel|Совпало|Обычный|1|0||
|White cathode light|Совпало|Скрытый|3|0|GlowtubeBehaviour|
|White LED Bulb|Совпало|Скрытый|4|0|LEDBulbBehaviour|
|Winch|Совпало|Обычный|5|0|WinchBehaviour|
|Wing|Совпало|Обычный|1|0||
|Wooden Chair|Совпало|Обычный|1|0||
|Wooden Pillar|Совпало|Обычный|1|0||
|Wooden Pole|Совпало|Обычный|1|0||
|Wooden Table|Совпало|Обычный|1|0||
|Wooden Wheel|Совпало|Обычный|1|0||
|Worm Staff|Совпало|Обычный|1|0||
|Wrench|Совпало|Обычный|1|0||
|Yellow cathode light|Совпало|Скрытый|3|0|GlowtubeBehaviour|
|Zombie Syringe|Совпало|Обычный|1|0|ZombieSyringe|
