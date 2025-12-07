Imports System.Collections.Generic

Public Module LegacyGlobals
    Private _state As Dictionary(Of String, Object) = New Dictionary(Of String, Object)(StringComparer.OrdinalIgnoreCase)
    Private _snapshot As Dictionary(Of String, Object) = New Dictionary(Of String, Object)(StringComparer.OrdinalIgnoreCase)

    Public Sub LoadFrom(context As IDictionary(Of String, Object))
        _snapshot = New Dictionary(Of String, Object)(context, StringComparer.OrdinalIgnoreCase)
        _state = New Dictionary(Of String, Object)(_snapshot, StringComparer.OrdinalIgnoreCase)
    End Sub

    Public Function DumpState() As Dictionary(Of String, Object)
        Dim delta = New Dictionary(Of String, Object)(StringComparer.OrdinalIgnoreCase)

        For Each kvp In _state
            Dim originalValue As Object = Nothing
            If (Not _snapshot.TryGetValue(kvp.Key, originalValue)) Then
                delta(kvp.Key) = kvp.Value
                Continue For
            End If

            If originalValue Is Nothing AndAlso kvp.Value IsNot Nothing Then
                delta(kvp.Key) = kvp.Value
            ElseIf originalValue IsNot Nothing AndAlso Not originalValue.Equals(kvp.Value) Then
                delta(kvp.Key) = kvp.Value
            End If
        Next

        Return delta
    End Function

    Public Function TryGet(key As String, defaultValue As Object) As Object
        If _state.ContainsKey(key) Then
            Return _state(key)
        End If

        Return defaultValue
    End Function

    Public Sub [Set](key As String, value As Object)
        _state(key) = value
    End Sub
End Module
