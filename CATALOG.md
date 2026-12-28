# Проверка каталога PlayLink 0.1.11 • 1.28.81

Для 305 записей просмотрены компоненты префаба. Для 275 доступных объектов тест создавал предмет, отправлял одиночную активацию первому PhysicalBehaviour и воспроизводил пакеты на копии в том же процессе. Через несколько кадров сравнивались имена видимых спрайтов и флаги эмиссии частиц. Совпадение одного кадра не проверяет все действия, звук, цвета, непрерывную активацию и физику. Случайные следы взрывов, остаточные частицы и разрушение объектов влияют на результат. У Sentry Turret зарегистрированы ошибки FirearmBehaviour.Start на обеих сторонах.

236 совпадений, 27 различий, 11 незавершённых сравнений, 1 ошибка запуска компонента. 29 скрытых и 1 заблокированный предмет проверены только по составу.

|Предмет|Результат|Спрайты|Системы частиц|Обработчики Use кроме PhysicalBehaviour|
|---|---|---:|---:|---|
|1000kg Weight|Совпало|1|0||
|9mm Pistol|Совпало|2|0|FirearmBehaviour|
|Accelerator|Совпало|1|8||
|Accumulator|Совпало|1|2|GeneratorBehaviour|
|Acid Syringe|Совпало|1|0|AcidSyringe|
|Activation Fuse|Совпало|1|0|UseEventTrigger|
|Activation Toggle|Совпало|3|0||
|Activation Transformer|Совпало|1|0||
|Activator Electrode|Совпало|13|0|ActivatorElectrodeBehaviour|
|Adhesive Coupler|Совпало|3|0|AdhesiveCouplerBehaviour|
|Adrenaline Syringe|Совпало|1|0|AdrenalineSyringe|
|AK-47|Совпало|3|0|FirearmBehaviour|
|Anchor|Совпало|1|0||
|Android|Совпало|14|0|GripBehaviour|
|Archelix Caster|Совпало|1|3|ArchelixCasterBehaviour|
|Assault Rifle|Совпало|3|0|FirearmBehaviour|
|Atom Bomb|Нет сравнения|2|0|AtomBombBehaviour|
|Axe|Совпало|2|0||
|Balloon|Совпало|1|2||
|Baseball Bat|Совпало|1|0||
|Battery|Совпало|1|1|GeneratorBehaviour|
|Bazooka|Совпало|1|8|UseEventTrigger, RocketLauncherBehaviour|
|Beam Repeater|Различия|3|6|BeamRepeaterBehaviour|
|Beam Rifle|Совпало|3|5|BeamformerBehaviour|
|Bell|Совпало|2|0|UniversalBellBehaviour|
|Bell A4|Скрыт|1|0|BellBehaviour|
|Bell B4|Скрыт|1|0|BellBehaviour|
|Bell C4|Скрыт|1|0|BellBehaviour|
|Bell C5|Скрыт|1|0|BellBehaviour|
|Bell D4|Скрыт|1|0|BellBehaviour|
|Bell E4|Скрыт|1|0|BellBehaviour|
|Bell F4|Скрыт|1|0|BellBehaviour|
|Bell G4|Скрыт|1|0|BellBehaviour|
|BG Signal Converter|Совпало|1|0|SignalConverterBehaviour|
|Bicycle|Совпало|8|0|EBikeBehaviour|
|Blaster|Совпало|6|2|BlasterBehaviour|
|Blaster Rifle|Совпало|8|2|BlasterBehaviour|
|Blood Flask|Совпало|2|0||
|Blood Tank|Совпало|2|3|BloodTankBehaviour|
|Blue cathode light|Скрыт|3|0|GlowtubeBehaviour|
|Blue LED Bulb|Скрыт|4|0|LEDBulbBehaviour|
|Boat Motor|Совпало|3|0|BoatMotorBehaviour|
|Bone Eating Syringe|Совпало|1|0|BoneEatingPoisonSyringe|
|Bottle|Совпало|2|0||
|Bowling Ball|Совпало|1|0||
|Bowling Pin|Совпало|1|0||
|BR Signal Converter|Совпало|1|0|SignalConverterBehaviour|
|Brick|Совпало|1|0||
|Brick Cube|Совпало|1|0||
|Brick Wall|Совпало|1|0||
|Bulletproof Sheet|Совпало|1|0||
|Bus|Совпало|13|0|CarBehaviour|
|Bus Chair|Совпало|1|0||
|Button|Различия|3|0||
|Buzzer|Совпало|2|0|BuzzerBehaviour|
|Capacitor Attachment|Совпало|1|0|BatteryAttachmentBehaviour|
|Car|Различия|58|17|VehicleBehaviour, CarHornBehaviour, SingleFloodlightBehaviour, ExplosiveBehaviour|
|Cardiopulmonary Bypass Machine|Совпало|11|0|CardiopulmonaryBypassMachineBehaviour|
|Cathode light|Совпало|3|0|CathodeLightBehaviour|
|Ceiling Turret|Различия|4|0|FirearmBehaviour|
|Centrifuge|Совпало|10|0|CentrifugeBehaviour|
|Chainsaw|Совпало|2|3|ChainsawBehaviour|
|Clamp|Совпало|2|0||
|Coagulation Syringe|Совпало|1|0|CoagulationSyringe|
|Cobblestone Wall|Совпало|1|0||
|Concrete slab|Совпало|1|0||
|Container Wagon|Совпало|5|0||
|Conveyor Belt|Совпало|6|0|ConveyorBeltBehaviour|
|Cooling Element|Совпало|3|0|HeatingElementBehaviour|
|Counter|Совпало|3|0|CounterBehaviour|
|Crate|Совпало|1|0||
|Crossbow|Совпало|2|1|ProjectileLauncherBehaviour, CrossbowBehaviour|
|Crossbow Bolt|Совпало|1|1||
|Crystal|Совпало|1|0||
|Dampening Box|Совпало|3|1|HoverboxBehaviour|
|De staf van Sinterklaas|Совпало|1|0||
|Death Syringe|Совпало|1|0|DeathSyringe|
|Decimator|Совпало|2|2|DecimatorBehaviour|
|Decoupler|Различия|2|4|UseEventTrigger|
|Defibrillator|Совпало|3|0|DefibrillatorBehaviour|
|Detached 120mm Cannon|Совпало|1|8|MachineGunBehaviour, UseEventTrigger|
|Detached 30mm HEAT Cannon|Совпало|1|7|MachineGunBehaviour|
|Detached Beam Cannon|Различия|2|0|BeamCannonBehaviour|
|Detached Laser Cannon|Совпало|1|6|BlasterBehaviour|
|Detached Ray Cannon|Различия|2|6|RayCannonBehaviour|
|Detector|Совпало|2|0|DetectorBehaviour|
|Disassembler|Совпало|1|4|GenericScifiWeapon40Behaviour|
|Dynamite|Нет сравнения|1|0|ExplosiveBehaviour|
|Electricity Transformer|Совпало|1|0|ElectricityTransformerBehaviour|
|Electromagnet|Совпало|1|1|MagnetBehaviour|
|EMP Generator|Совпало|2|0|EMPBehaviour|
|Empty Syringe|Совпало|1|0|EmptySyringe|
|Energy Sword|Различия|7|10|EnergySwordBehaviour|
|Energy Vessel Explosive|Нет сравнения|2|0|SeismicChargeBehaviour|
|Excalibur|Совпало|5|2|ExcaliburBehaviour|
|Explosive Rounds Attachment|Совпало|1|0|ExplosiveAttachmentBehaviour|
|Fan|Совпало|3|0|FanBehaviour|
|Fire Detector|Совпало|2|0|DetectorBehaviour|
|Fire Extinguisher|Совпало|2|0||
|Fireproofing Syringe|Совпало|1|0|FireproofSyringe|
|Fireworks|Совпало|2|1|FireworksBehaviour|
|Flamethrower|Нет сравнения|1|0||
|Flashlight|Совпало|2|0|SingleFloodlightBehaviour|
|Flashlight Attachment|Совпало|3|0|FlashlightAttachmentBehaviour|
|Flask|Совпало|2|0||
|Flintlock Pistol|Совпало|2|1|FirearmBehaviour, UseEventTrigger|
|Floodlight|Различия|3|0|SingleFloodlightBehaviour|
|Fluorescent Lamp|Различия|4|0|SingleFloodlightBehaviour|
|Freeze Syringe|Нет сравнения|1|0|FreezeSyringe|
|Freezeray|Различия|10|6||
|Fusion Bomb|Нет сравнения|4|0|AtomBombBehaviour|
|G1 Submachine Gun|Совпало|1|0|FirearmBehaviour|
|Gate|Совпало|4|0||
|Gatling Turret|Совпало|11|0|FirearmBehaviour|
|Gear 128|Скрыт|1|0||
|Gear 256|Скрыт|1|0||
|Gear 32|Скрыт|1|0||
|Gear 64|Скрыт|1|0||
|General Purpose Bomb|Нет сравнения|1|0|ExplosiveBehaviour|
|Generator|Совпало|1|3|GeneratorBehaviour|
|Giant Wooden Bowl|Совпало|1|0||
|Glass Pane|Нет сравнения|1|0||
|Gorse|Различия|9|1||
|Gorse Blood Flask|Совпало|2|0||
|Green cathode light|Скрыт|3|0|GlowtubeBehaviour|
|Green LED Bulb|Скрыт|4|0|LEDBulbBehaviour|
|Grenade Launcher|Различия|1|8|ProjectileLauncherBehaviour|
|Gyroscope Stabiliser|Совпало|2|0|GyrostabiliserBehaviour|
|Hammer|Различия|1|0||
|Handcannon|Совпало|2|0|FirearmBehaviour|
|Handgrenade|Различия|3|0|ExplosiveBehaviour, UseEventTrigger|
|Heart Monitor|Совпало|1|0|HeartMonitorBehaviour|
|Heating Element|Совпало|3|0|HeatingElementBehaviour|
|Heatray|Различия|12|6||
|Holographic Display|Совпало|3|0|DisplayBehaviour|
|Hover Thruster|Совпало|3|1|HoverThrusterBehaviour|
|Hovercar|Различия|33|1|HovercarBehaviour|
|Human|Различия|14|1|GripBehaviour|
|I-Beam|Различия|1|0||
|Immobility Field|Различия|3|1|ImmobilityFieldBehaviour|
|Incendiary Rounds Attachment|Совпало|1|0|IncendiaryAttachmentBehaviour, ExplosiveBehaviour|
|Industrial Generator|Совпало|1|1|GeneratorBehaviour|
|Industrial Gyrostabiliser|Совпало|2|0|IndustrialGyrostabiliserBehaviour|
|Industrial Piston|Совпало|2|0|PistonBehaviour|
|Infrared Thermometer|Совпало|1|0|InfraredThermometer|
|Insulator|Совпало|1|0||
|Ion Cannon|Различия|2|7|ProjectileLauncherBehaviour|
|Ion Thruster|Совпало|1|4|IonThrusterBehaviour|
|Jet Engine|Совпало|4|0|JetEngineBehaviour|
|Jukebox|Совпало|2|0|JukeboxBehaviour|
|Key Trigger|Совпало|2|0||
|Knife|Совпало|1|0||
|Knockout Syringe|Различия|1|0|KnockoutSyringe|
|Lagbox|Совпало|2|0|LagboxBehaviour|
|Lance|Различия|1|0||
|Landmine|Совпало|1|0|ExplosiveBehaviour|
|Large Bush|Совпало|31|4||
|Laser Attachment|Совпало|1|2|LaserBehaviour, ScopeAttachmentBehaviour|
|Laser Pointer|Совпало|1|2|LaserBehaviour|
|Laser Receiver|Совпало|2|0||
|Laser sentry turret|Совпало|4|2|LaserTurretBehaviour|
|Launch Platform|Совпало|2|0|AerialFaithPlateBehaviour|
|LED Bulb|Совпало|4|0|LEDBulbBehaviour|
|Life Detector|Совпало|2|0|DetectorBehaviour|
|Life Syringe|Совпало|1|0|LifeSyringe|
|Light Machine Gun|Совпало|2|0|FirearmBehaviour|
|Lightbulb|Совпало|4|6|BulbBehaviour|
|Liquid Canister|Совпало|1|0||
|Liquid Duplicator|Совпало|3|0|LiquidDuplicatorBehaviour|
|Liquid Level Detector|Скрыт|5|0||
|Liquid Outlet|Совпало|1|3||
|Liquid Pressuriser|Совпало|2|0|LiquidPumpBehaviour|
|Liquid Valve|Совпало|3|0|ValveBehaviour|
|Liquidentifier|Совпало|8|0|LiquidentifierBehaviour|
|Machine Blaster|Совпало|8|2|BlasterBehaviour|
|Machine Gun|Совпало|2|7|MachineGunBehaviour|
|Magnum Revolver|Различия|2|0|FirearmBehaviour, UseEventTrigger|
|Mending Syringe|Совпало|1|0|MendingSyringe|
|Metal Cube|Совпало|1|0||
|Metal Detector|Совпало|2|0|DetectorBehaviour|
|Metal Pole|Совпало|1|0||
|Metal Pyramid|Совпало|1|0||
|Metal Semicircle|Совпало|1|0||
|Metal Wheel|Совпало|1|0||
|Metronome|Совпало|2|0|MetronomeBehaviour|
|Mini Thruster|Совпало|1|2|ThrusterbedBehaviour|
|Minigun|Совпало|1|0|FirearmBehaviour, MinigunBehaviour|
|Mirror|Совпало|1|0||
|Missile Launcher|Совпало|2|3|ProjectileLauncherBehaviour, UseEventTrigger|
|Motion Detector|Совпало|2|0|DetectorBehaviour|
|Motorised Wheel|Совпало|2|0|CarBehaviour|
|Naval Mine|Нет сравнения|4|0|ExplosiveBehaviour|
|Nitroglycerine Flask|Совпало|2|0||
|Normal Sized Gun|Заблокирован|1|0|ProjectileLauncherBehaviour|
|Office Chair|Совпало|4|0||
|Office Computer|Совпало|2|0||
|Office Keyboard|Совпало|1|1|UseEventTrigger|
|Office Monitor|Совпало|4|0||
|Office Table|Совпало|3|0||
|Oil Flask|Совпало|2|0||
|Old Car|Скрыт|10|1|CarBehaviour, ExplosiveBehaviour|
|Old Mini Thruster|Скрыт|1|2|ThrusterbedBehaviour|
|Old Tank|Скрыт|12|0|CarBehaviour, TankBarrelBehaviour|
|Old Thruster|Скрыт|1|2|ThrusterbedBehaviour|
|Old Thrusterbed|Скрыт|1|2|ThrusterbedBehaviour|
|Painkiller Syringe|Совпало|1|0|PainKillerSyringe|
|Particle Projector|Совпало|2|6|ParticleMachineBehaviour|
|Physics Gun|Совпало|3|3||
|Pine Tree|Совпало|99|35||
|Pink Explosive|Нет сравнения|1|0|ExplosiveBehaviour|
|Pink Syringe|Совпало|1|0|PinkSyringe|
|Pistol|Совпало|2|0|FirearmBehaviour|
|Piston|Совпало|2|0|PistonBehaviour|
|Plank|Совпало|1|0||
|Plastic Barrel|Совпало|1|0||
|Plastic Explosive|Нет сравнения|1|0|ExplosiveBehaviour|
|Plate|Совпало|1|0||
|Pointer|Совпало|3|0|PointerBehaviour|
|Power Gauge|Совпало|2|0||
|Power Hammer|Совпало|11|0||
|Pressure Valve|Совпало|3|0|LiquidPressureValveBehaviour|
|Propeller|Совпало|3|0|FanBehaviour|
|Pulse Drum|Совпало|2|1|PulseDrumBehaviour, UseEventTrigger|
|Pumpkin|Совпало|2|0||
|Purple cathode light|Скрыт|3|0|GlowtubeBehaviour|
|Radio|Совпало|2|0|TransmitterBehaviour|
|Railgun|Совпало|12|4|RailgunBehaviour|
|Ramp|Совпало|1|0||
|Reconstructor|Совпало|1|0|HealthGunBehaviour|
|Red Barrel|Совпало|1|0|ExplosiveBehaviour|
|Red cathode light|Скрыт|3|0|GlowtubeBehaviour|
|Red LED Bulb|Скрыт|4|0|LEDBulbBehaviour|
|Resistor|Совпало|2|0||
|Resizable Housing|Совпало|1|0||
|Revolver|Различия|2|0|FirearmBehaviour, UseEventTrigger|
|RG Signal Converter|Совпало|1|0|SignalConverterBehaviour|
|Rifle|Совпало|2|0|FirearmBehaviour|
|Rigidifier|Совпало|1|0|FreezeGunBehaviour|
|Rocket Launcher|Совпало|1|3|RocketLauncherBehaviour, UseEventTrigger|
|Rod|Совпало|1|0||
|Rotor|Совпало|3|0|RotorBehaviour|
|Scherbenwerfer|Совпало|2|0|ProjectileLauncherBehaviour|
|Scope Attachment|Совпало|1|0|ScopeAttachmentBehaviour|
|Sentry Turret|Ошибка Start|4|0|FirearmBehaviour|
|Servo|Совпало|4|0|MotorisedHingeBehaviour|
|Shock Detector|Совпало|1|0||
|Shotgun|Совпало|3|0|FirearmBehaviour|
|Signal Flare|Совпало|2|4|FlareBehaviour|
|Signal Light|Совпало|3|0|SignalLightModeBehaviour|
|Siren|Совпало|1|0|SirenBehaviour|
|Slider|Совпало|2|0||
|Small Boulder|Совпало|1|0||
|Small Bush|Совпало|10|1||
|Small Button|Совпало|3|0||
|Small I-Beam|Совпало|1|0||
|Sniper Rifle|Совпало|3|0|FirearmBehaviour|
|Soap|Совпало|1|0||
|Soviet Submachine Gun|Совпало|2|0|FirearmBehaviour|
|Spear|Совпало|1|0||
|Speedometer|Совпало|2|0|SpeedometerBehaviour|
|Spike|Совпало|1|0||
|Spike Grenade|Совпало|2|0|SpikeGrenadeBehaviour|
|Spike Rifle|Совпало|5|0|ProjectileLauncherBehaviour|
|Spot Light|Совпало|4|0|SingleFloodlightBehaviour|
|Stick|Совпало|1|0||
|Sticky Grenade|Совпало|2|0|ExplosiveBehaviour|
|Stielhandgranate|Совпало|3|0|ExplosiveBehaviour|
|Stone Brick|Совпало|1|0||
|Stone Brick Wall|Совпало|1|0||
|Stormbaan|Совпало|1|6||
|Structural Pillar|Совпало|1|0||
|Stunner|Совпало|1|0|ProjectileLauncherBehaviour|
|Submachine Gun|Совпало|2|0|FirearmBehaviour|
|Sword|Совпало|1|0||
|Tall Tree|Совпало|63|8||
|Tank|Совпало|15|2|CarBehaviour, TankBarrelBehaviour, ExplosiveBehaviour|
|Television|Совпало|4|2|TelevisionBehaviour|
|Tempered Glass Pane|Совпало|1|0||
|Tesla Coil|Различия|1|0||
|Text Display|Совпало|2|0|DisplayBehaviour|
|Thermometer|Совпало|2|0|ThermometerBehaviour|
|Thruster|Совпало|1|2|ThrusterbedBehaviour|
|Thrusterbed|Совпало|1|2|ThrusterbedBehaviour|
|Timed Gate|Совпало|4|0|TimedGateBehaviour|
|Toggleable Mirror|Совпало|1|0||
|Torch|Различия|1|2||
|Truck|Совпало|13|1|CarBehaviour, UseBubbler, TruckDoorBehaviour, ExplosiveBehaviour|
|Ultra Strength Syringe|Совпало|1|0|UltraStrengthSyringe|
|Vase|Совпало|1|0||
|Water Breathing Syringe|Совпало|1|0|WaterBreathingSyringe|
|Water Detector|Скрыт|2|0|DetectorBehaviour|
|Wheel|Совпало|1|0||
|White cathode light|Скрыт|3|0|GlowtubeBehaviour|
|White LED Bulb|Скрыт|4|0|LEDBulbBehaviour|
|Winch|Совпало|5|0|WinchBehaviour|
|Wing|Совпало|1|0||
|Wooden Chair|Совпало|1|0||
|Wooden Pillar|Совпало|1|0||
|Wooden Pole|Совпало|1|0||
|Wooden Table|Совпало|1|0||
|Wooden Wheel|Совпало|1|0||
|Worm Staff|Совпало|1|0||
|Wrench|Совпало|1|0||
|Yellow cathode light|Скрыт|3|0|GlowtubeBehaviour|
|Zombie Syringe|Совпало|1|0|ZombieSyringe|