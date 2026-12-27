# OVERTIME: возврат к регрессии, 27.12.2026

Исходный полный прогон 26.12 на c95383e: EditMode 469/469; PlayMode 799/845 (46 падений, 0 пропусков). Полный набор после правок повторно не запускался.

Проверка 27.12 в уже открытом редакторе: повторены все 46 упавших сценариев и три соседних случая (временная блокировка резерва, заблокированная стартовая позиция, игровой генератор щита). Первый повтор: 22/49 зелёных, то есть 19 из исходных 46 и все три соседних случая. Центровка камеры прошла при повторе без изменения её кода: это не доказанный фикс.

Отдельный завершающий прогон Severance: 1/1 после поправки учёта целых HP. Выстрел попадает в анатомический коллайдер, диск отскакивает от двух тел, растёт сила, отмотка воспроизводит отскок. В итоге 20/46 исходных красных прошли при перепроверке, 26 воспроизводятся; это не итог нового полного прогона и не 20 исправленных игровых багов.

### Что восстановлено

- Пустая арена с геометрически невозможным резервом: после таймаута поиск заканчивает проверку всех поз без искусственных пауз (не более 10 новых поз за тик). Невозможный слот не приносит убийства, оставшиеся реальные цели и выход работают. Необратимого исключения по временной помехе или одному неудачному поиску нет.
- Точное истощение наложенного и личного щитов: остаток меньше тысячной единицы не поглощает следующий удар. В обеих ветках кампании проверены исчезновение обоих щитов, сохранение HP на поглощённом ударе и попадание следующего удара в здоровье.
- В тестах обеих веток и развилок игрок проходит реальные дверные створки с кадрами анимации. Проверены напольные, настенные и потолочные крепления турелей; EX-01 наносит периодический урон только с нужной поверхности; восстановление не повторяет звуки прибытия. Бонус к урону от уязвимой задней точки не переносится на заднюю часть ноги.

### Открытые проверки

Ниже — наблюдения, а не утверждение, что все ошибки старые или все они появились в последнем пакете. При визуальном редизайне приоритетно сверить планировки, освещение и материалы в сцене; при замене второго босса не переносить специально устаревшие требования старой арены. Импорт, временные результаты и изменения атласа TextMesh Pro не являются частью фиксов.

- AnnexNightPlayTests.LiveActsAndAlternateAnnexRoomsReachTheSameGradeWithOneAuthoredFacade
- DeadAirIntegrationTests.QueuedReticleAndActualGunMirrorTheClosestBeatWithoutText
- DeadAirLiveScalePlayTests.EnlargedActualPivotsStayInsideTheBowlAndOwnTheirShootableGeometry
- DeadAirPortraitPlayTests.LiveTheatreBeamsRespectTheShellAndKeepFocusOnTheAuthoritativeCore
- DeadAirR02AssetPlayTests.LiveOfficialR02BindsOneAngledReadableCrtAndCassetteAheadOfGrip
- DeadAirSphereEntrancePlayTests.LiveAtriumArrivalWalksThroughThePhysicalApproachThenTravelsAroundTheThirtyEightMetreShell
- LegendaryNativeRemotesPlayModeTests.ChainOfCustodyMotorJumpMovesOnlyActuallyLinkedVisibleGuards(False)
- MeridianCouriersTests.LivePlayerChannelsUseTheMixerAndFallSilentAcrossPauseAndReverse
- MeridianExhibitsTests.ARealGalleryUsesSharedArtBehindItsMagneticWallsAtAnyOrientation
- MeridianFlowTests.EveryFloorAndMultipleSeedsPreserveEntryClearanceAndOfferRealAlternatePaths
- PerkTemporalEndpointPlayTests.BulletTimeAndUnstartedRewindDoNotSpawnBlast
- PerkTemporalEndpointPlayTests.KnifeWaveIsActualPiercingProjectileWithTunedDamage(1,0.35f)
- PerkTemporalEndpointPlayTests.KnifeWaveIsActualPiercingProjectileWithTunedDamage(2,0.5f)
- PerkTemporalEndpointPlayTests.KnifeWaveIsActualPiercingProjectileWithTunedDamage(3,0.75f)
- ReloadViewportPlayTests.BeatCassetteClearsTheSameFrustumAndRestoresWithoutExtendingNativeService
- SecurityPlaygroundTests.SecurityUnitMovesAroundCoverAfterDetectingPlayerOrTakingDamage(True)
- SecurityRouteTests.SweepingTrapRestoresItsExactWarningAndCurtainPrintsAtBothContactPlanes
- SeveranceMkIITests.ImportedIndependentWeaponEntersLateRequisitionsWithoutReplacingOlderSerials
- ShiftConsolePlayModeTests.ShiftCommandsRespectBoundsAndLockDuringRewardSelection
- Stage052PlayModeTests.ActiveArenaKeepsHotLoopAllocationsBounded
- Stage052PlayModeTests.CalibratedAdsPreservesPhysicalSightsAndScopeHousingWithoutAHudCrosshair
- Stage05CPresentationTests.EquipmentSlipReusesTheInlayDesignAndDoesNotObscureCenter
- Stage05CPresentationTests.EveryElementHasItsOwnMuzzleGeometryAndItsRealTradeoff
- Stage05CPresentationTests.FieldOpticsFollowCompatibleLoadoutsAndReleaseTheOldScope
- Stage05CPresentationTests.PresentationAssetsResolveAfterImport
- TemporalPlaygroundTests.FocusLossCommitsAndDiscardsPendingInputAndLargeFramesAreBounded
