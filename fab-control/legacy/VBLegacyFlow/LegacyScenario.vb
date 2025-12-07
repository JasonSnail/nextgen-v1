Public Module LegacyScenario
    Public Function Run(stepName As String) As LegacyScenarioResult
        Dim normalized = If(stepName, String.Empty).Trim().ToLowerInvariant()

        Select Case normalized
            Case "verifyfoup"
                LegacyGlobals.[Set]("FoupVerified", True)
                Return New LegacyScenarioResult With {.NextStep = "LoadRecipe"}
            Case "clamp"
                LegacyGlobals.[Set]("Clamped", True)
                Return New LegacyScenarioResult With {.NextStep = "VerifyFoup"}
            Case "loadrecipe"
                LegacyGlobals.[Set]("RecipeLoaded", True)
                Return New LegacyScenarioResult With {.NextStep = "Done"}
            Case Else
                Return New LegacyScenarioResult With {.NextStep = Nothing}
        End Select
    End Function
End Module
