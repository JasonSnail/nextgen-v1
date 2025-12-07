Public Module VBLegacyBridge
    Public Function RunScenario(scenario As String, stepName As String) As LegacyScenarioResult
        Dim normalized = If(scenario, String.Empty).Trim().ToLowerInvariant()

        Select Case normalized
            Case "legacy", "main"
                Return LegacyScenario.Run(stepName)
            Case Else
                Return LegacyScenario.Run(stepName)
        End Select
    End Function
End Module
