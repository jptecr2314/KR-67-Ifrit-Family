function Get-Kr67CrewBuildInputs([string]$Repo, [string]$Managed) {
    $references = @('UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','UnityEngine.AudioModule','UnityEngine.TextRenderingModule',
        'Mirage.SocketLayer','Rewired_Core','UniTask','Unity.TextMeshPro') |
        ForEach-Object { "/reference:$Managed/$_.dll" }
    $sources = @('Kr67Navigation.cs','Kr67NavigationMap.cs','Kr67WsoTactical.cs','Kr67Multicrew.cs','Kr67Multicrew.DeathFeed.cs','Kr67Multicrew.Ejection.cs','Kr67Multicrew.SinglePlayer.cs',
        'Kr67CrewChoice.cs','Kr67CrewList.cs','Kr67WsoInputs.cs',
        'Kr67CrewMatchmaking.cs','Kr67CrewSelector.cs','Kr67CameraLifetime.cs','Kr67WsoControls.cs',
        'Kr67WsoView.cs','Kr67WsoDisplay.cs','Kr67WsoCockpitGeometry.cs','Kr67WsoMfdNavigation.cs','Kr67WsoHmd.cs',
        'Kr67WsoPointer.cs','Kr67RearEjection.cs') | ForEach-Object { "$Repo/src/Kr67Family/$_" }
    return @($references) + @($sources)
}
