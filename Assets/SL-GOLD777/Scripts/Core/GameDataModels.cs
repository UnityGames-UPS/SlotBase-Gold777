using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

#region Server Communication Models

[Serializable]
public class InitData
{
    public string id = "initData";
    public ServerGameData gameData;
    public ServerFeatures features;
    public ServerUIData uiData;
    public ServerPlayer player;
    public JackpotData jackpotData;
}

[Serializable]
public class JackpotData
{
    public JackpotValues values;

}

[Serializable]
public class JackpotValues
{
    public string miniJackpot;
    public string minorJackpot;
    public string majorJackpot;
    public string grandJackpot;
}

[Serializable]
public class JackpotSyncData
{
    public string gameId;
    public JackpotValues values;
}

[Serializable]
public class ServerGameData
{
    public List<List<int>> lines;
    public List<double> bets;
    public double creditDivisor = 1;
    // Nullable so the client can distinguish an omitted field from an explicit 1.
    public int? totalLines;
}

[Serializable]
public class ServerFeatures
{
    public SymbolCombinationFeature anyBars;
    public SymbolCombinationFeature barWhite7;
    public SymbolCombinationFeature mixedSevens;
    [JsonProperty("GreenBluepink")]
    public SymbolCombinationFeature GreenBluepink;
    public SymbolCombinationFeature sevendoublebar;
    public SymbolCombinationFeature sevensinglebar;
    public SymbolCombinationFeature seventriplebar;
    [JsonProperty("mixedbars&sevens")]
    public SymbolCombinationFeature mixedBarsAndSevens;
    public SymbolCombinationFeature singledoubletriple;
    public ToggleFeature multiplierWild;
    public MultiplierOnlyWinFeature multiplierOnlyWin;
    public MultiplierJackpotsFeature multiplierJackpots;
}

[Serializable]
public class SymbolCombinationFeature
{
    [JsonIgnore]
    public bool enabled;
    [JsonIgnore]
    public double payout;
    [JsonIgnore]
    public bool hasEnabled;
    [JsonIgnore]
    public bool hasPayout;

    // Keep the backend value lossless: symbols can contain strings, numbers, or nested arrays.
    [JsonProperty("symbols")]
    public JToken symbols;
    [JsonProperty("sequence")]
    public JToken sequence;

    [JsonProperty("enabled")]
    private bool? BackendEnabled
    {
        set
        {
            hasEnabled = value.HasValue;
            if (value.HasValue) enabled = value.Value;
        }
    }

    [JsonProperty("payout")]
    private double? BackendPayout
    {
        set
        {
            hasPayout = value.HasValue;
            if (value.HasValue) payout = value.Value;
        }
    }
}

[Serializable]
public class ToggleFeature
{
    public bool enabled;
}

[Serializable]
public class MultiplierOnlyWinFeature
{
    public bool enabled;
    public int maxMultiplierSymbols;
    public int minMultiplierSymbols;
}

[Serializable]
public class MultiplierJackpotsFeature
{
    public bool enabled;
    public List<MultiplierJackpotCombination> combinations;
}

[Serializable]
public class MultiplierJackpotCombination
{
    [JsonIgnore]
    public bool enabled;
    [JsonIgnore]
    public double payout;
    [JsonIgnore]
    public bool hasEnabled;
    [JsonIgnore]
    public bool hasPayout;

    [JsonProperty("symbols")]
    public JToken symbols;
    [JsonProperty("sequence")]
    public JToken sequence;

    [JsonProperty("enabled")]
    private bool? BackendEnabled
    {
        set
        {
            hasEnabled = value.HasValue;
            if (value.HasValue) enabled = value.Value;
        }
    }

    [JsonProperty("payout")]
    private double? BackendPayout
    {
        set
        {
            hasPayout = value.HasValue;
            if (value.HasValue) payout = value.Value;
        }
    }
}

[Serializable]
public class ServerUIData
{
    public PaylineData paylines;
}

[Serializable]
public class PaylineData
{
    public List<ServerSymbolInfo> symbols;
}

[Serializable]
public class ServerSymbolInfo
{
    public int id;
    public string name;
    public string group;
    public List<double> multiplier;
    public double payout;
    public string description;
    public int minMatch;
}

[Serializable]
public class ServerPlayer
{
    public double balance;
}

[Serializable]
public class ServerSpinResponse
{
    public string id = "spinResult";
    public bool success;
    public List<List<string>> matrix;
    public ServerPlayerBalance player;
    public ServerPayload payload;
}

[Serializable]
public class ServerPlayerBalance
{
    public double? balance;
}

[Serializable]
public class ServerPayload
{
    public List<List<string>> reels;
    public double totalWin;
    public double winAmount;
    public double grandTotalWin;
    public List<ServerWinLine> winningLines;
    public List<ServerWinLine> winLines;
    public List<ServerWinLine> lineWins;
    public bool isRoundOver;
    public double totalRoundWin;
    public double netReturnRatio;
    public List<ServerWaysWin> waysWins;
}

[Serializable]
public class ServerWinLine
{
    public int lineId = -1;
    public int lineIndex = -1;
    public object symbolId;
    public string symbol;
    public string symbolName;
    public object positions;
    public List<ServerPosition> matchedPositions;
    public double payout;
    public double winAmount;
    public double totalWin;
    public double multiplier;
    public double wildMultiplier;
    public string winType;
}

[Serializable]
public class ServerWaysWin
{
    public int symbolId;
    public int matchCount;
    public int waysCount;
    public List<ServerPosition> matchedPositions;
    public double basePayout;
    public double appliedMultiplier;
    public double winInCredits;
    public double winInCash;
    public string winType;
}

[Serializable]
public class ServerPosition
{
    public int row;
    public int col;
}



[Serializable]
public class SpinRequest
{
    public string type = "SPIN";
    public SpinPayload payload;
}

[Serializable]
public class SpinPayload
{
    public int betIndex;
}

[Serializable]
public class JackpotOpenRequest
{
    public string type = "JACKPOT_OPEN";
    public JackpotOpenPayload payload = new JackpotOpenPayload();
}

[Serializable]
public class JackpotOpenPayload
{
  public string tier;
}

#endregion

#region Game Configuration (Client Side Converted)

[Serializable]
public class GameConfig
{
    public int reelCount = 3;
    public int rowCount = 3;
    public int symbolCount = 12;
    public int paylineCount = 1;
    public List<List<int>> paylines;
    public List<double> availableBets;
    public List<SymbolInfo> symbols;

    public double creditDivisor = 1.0;
    public ServerFeatures features;
}

[Serializable]
public class SymbolInfo
{
    public int id;
    public string name;
    public string description;
    public string group;
    public List<double> multipliers;
    public bool isWild;
    public int wildMultiplier = 1;
    public int minMatch;
}

#endregion

#region Player & Game State (Client Side)

[Serializable]
public class PlayerData
{
    public double balance;
    public int currentBetIndex;
}

[Serializable]
public class SpinResult
{
    public List<List<int>> resultMatrix;
    // The one resolved total used by both settlement and UI presentation.
    public double totalWin;
    public double winAmount;
    public double grandTotalWin;
    public List<WinLine> winLines;
    public PlayerData playerData;
    public bool hasAuthoritativePlayerBalance;
    public bool isRoundOver;
}

[Serializable]
public class WinLine
{
    public int lineId;
    public int symbolId;
    public List<int> positions;
    public double winAmount;
    public string condition;
}

#endregion

#region Platform Communication

[Serializable]
public class AuthData
{
    public string token;
    public string socketURL;
    public string nameSpace;
}

#endregion

#region Enums

public enum GameState
{
    Initializing,
    Idle,
    Spinning,
    Stopping,
    ShowingWin
}

public enum SpinSpeed
{
    Normal,
    Turbo,
    QuickSpin
}

#endregion

#region Helper Classes for Conversion

public static class InitDataConverter
{
    internal static GameConfig ConvertToGameConfig(InitData serverData)
    {
        const int Gold777ReelCount = 3;
        int validLineCount = CountValidPaylines(serverData?.gameData?.lines, Gold777ReelCount);
        int paylineCount = ResolvePaylineCount(serverData?.gameData, validLineCount);

        var config = new GameConfig
        {
            reelCount = Gold777ReelCount,
            rowCount = 3,
            symbolCount = (serverData?.uiData?.paylines?.symbols != null) ? serverData.uiData.paylines.symbols.Count : 12,
            paylineCount = paylineCount,
            paylines = serverData?.gameData?.lines,
            availableBets = serverData?.gameData?.bets,
            creditDivisor = (serverData?.gameData != null && serverData.gameData.creditDivisor > 0) ? serverData.gameData.creditDivisor : 1.0,
            features = serverData?.features,
            symbols = new List<SymbolInfo>()
        };

        if (serverData?.uiData?.paylines?.symbols != null)
        {
            foreach (var serverSymbol in serverData.uiData.paylines.symbols)
            {
                var symbolInfo = new SymbolInfo
                {
                    id = serverSymbol.id,
                    name = serverSymbol.name,
                    description = serverSymbol.description,
                    group = serverSymbol.group,
                    multipliers = new List<double>(),
                    isWild = serverSymbol.multiplier != null && serverSymbol.multiplier.Count > 0,
                    wildMultiplier = (serverSymbol.multiplier != null && serverSymbol.multiplier.Count > 0)
                        ? (int)serverSymbol.multiplier[0]
                        : 1,
                    minMatch = serverSymbol.minMatch > 0 ? serverSymbol.minMatch : 3
                };

                symbolInfo.multipliers.Add(serverSymbol.payout);
                config.symbols.Add(symbolInfo);
            }
        }

        return config;
    }

    private static int ResolvePaylineCount(ServerGameData gameData, int validLineCount)
    {
        if (gameData != null && gameData.totalLines.HasValue && gameData.totalLines.Value > 0)
        {
            if (validLineCount > 0 && gameData.totalLines.Value != validLineCount)
            {
                UnityEngine.Debug.LogWarning($"[Gold777 Backend Init] Conflicting payline configuration: gameData.totalLines={gameData.totalLines.Value}, but validated gameData.lines count={validLineCount}. Preserving explicit totalLines.");
            }

            return gameData.totalLines.Value;
        }

        if (validLineCount > 0)
        {
            UnityEngine.Debug.Log($"[Gold777 Backend Init] gameData.totalLines is absent; derived paylineCount={validLineCount} from validated gameData.lines.");
            return validLineCount;
        }

        UnityEngine.Debug.LogWarning("[Gold777 Backend Init] No explicit totalLines or valid line definitions were supplied; retaining compatibility fallback paylineCount=1.");
        return 1;
    }

    private static int CountValidPaylines(List<List<int>> lines, int reelCount)
    {
        if (lines == null || lines.Count == 0) return 0;

        int validLineCount = 0;
        for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
        {
            List<int> line = lines[lineIndex];
            if (line == null || line.Count != reelCount)
            {
                UnityEngine.Debug.LogWarning($"[Gold777 Backend Init] Ignoring malformed gameData.lines[{lineIndex}]: expected {reelCount} row entries.");
                continue;
            }

            bool valid = true;
            for (int reelIndex = 0; reelIndex < line.Count; reelIndex++)
            {
                if (line[reelIndex] < 0 || line[reelIndex] >= 3)
                {
                    valid = false;
                    break;
                }
            }

            if (valid) validLineCount++;
            else UnityEngine.Debug.LogWarning($"[Gold777 Backend Init] Ignoring malformed gameData.lines[{lineIndex}]: row indices must be in the Gold 777 range 0-2.");
        }

        return validLineCount;
    }

    internal static PlayerData ConvertToPlayerData(ServerPlayer serverPlayer, int defaultBetIndex = 0)
    {
        return new PlayerData
        {
            balance = serverPlayer != null ? serverPlayer.balance : 0,
            currentBetIndex = defaultBetIndex
        };
    }

    internal static SpinResult ConvertServerResponseToSpinResult(ServerSpinResponse serverResponse, GameConfig gameConfig)
    {
        double winAmountVal = 0;
        if (serverResponse.payload != null)
        {
            winAmountVal = serverResponse.payload.winAmount > 0 ? serverResponse.payload.winAmount : serverResponse.payload.totalWin;
        }

        bool hasAuthoritativePlayerBalance = serverResponse.player != null && serverResponse.player.balance.HasValue;

        double grandTotalWinVal = (serverResponse.payload != null && serverResponse.payload.grandTotalWin > 0)
            ? serverResponse.payload.grandTotalWin 
            : winAmountVal;

        List<ServerWinLine> serverWinLines = SelectWinningLines(serverResponse.payload);
        List<WinLine> convertedWinLines = ConvertWinningLines(serverWinLines, serverResponse.payload?.waysWins, gameConfig);
        UnityEngine.Debug.Log($"[Gold777 Wins] Backend lines={serverWinLines?.Count ?? 0} | ways={serverResponse.payload?.waysWins?.Count ?? 0} | converted={convertedWinLines.Count}");

        var result = new SpinResult
        {
            resultMatrix = ConvertReelsToMatrix(serverResponse.payload?.reels, serverResponse.matrix, serverResponse.payload?.waysWins, gameConfig),
            totalWin = grandTotalWinVal,
            winAmount = winAmountVal,
            grandTotalWin = grandTotalWinVal,
            winLines = convertedWinLines,

            playerData = new PlayerData
            {
                // This value is read only when hasAuthoritativePlayerBalance is true.
                // Gold 777 must not infer an account balance from a legacy credit divisor.
                balance = hasAuthoritativePlayerBalance ? serverResponse.player.balance.Value : 0,
                currentBetIndex = 0
            },
            hasAuthoritativePlayerBalance = hasAuthoritativePlayerBalance,
            isRoundOver = serverResponse.payload != null && serverResponse.payload.isRoundOver
        };

        return result;
    }

    private static List<ServerWinLine> SelectWinningLines(ServerPayload payload)
    {
        if (payload?.winningLines != null && payload.winningLines.Count > 0) return payload.winningLines;
        if (payload?.winLines != null && payload.winLines.Count > 0) return payload.winLines;
        return payload?.lineWins;
    }

    private static List<List<int>> ConvertReelsToMatrix(List<List<string>> serverReels, List<List<string>> serverMatrix, List<ServerWaysWin> waysWins, GameConfig gameConfig)
    {
        var sourceReels = serverMatrix ?? serverReels;
        int rowCount = gameConfig != null ? gameConfig.rowCount : 3;
        int reelCount = gameConfig != null ? gameConfig.reelCount : 3;

        if (sourceReels == null || sourceReels.Count == 0)
        {
            UnityEngine.Debug.LogError("Invalid server reels/matrix: sourceReels is null or empty. No local fallback result will be displayed.");
            return null;
        }

        int totalRows = sourceReels.Count;
        int totalCols = sourceReels[0].Count;

        var matrix = new List<List<int>>();

        for (int col = 0; col < totalCols; col++)
        {
            var column = new List<int>();
            for (int row = 0; row < totalRows; row++)
            {
                if (col < sourceReels[row].Count)
                {
                    string symbolStr = sourceReels[row][col];
                    if (int.TryParse(symbolStr, out int symbolId) && symbolId >= 0 && symbolId <= 6)
                    {
                        column.Add(symbolId);
                    }
                    else
                    {
                        UnityEngine.Debug.LogError($"[Gold777 Result] Invalid backend symbol ID at matrix row={row}, column={col}. The result will not be displayed.");
                        return null;
                    }
                }
                else
                {
                    UnityEngine.Debug.LogError($"[Gold777 Result] Malformed backend matrix: row={row} does not contain column={col}. The result will not be displayed.");
                    return null;
                }
            }
            matrix.Add(column);
        }

        return matrix;
    }

    private static List<List<int>> GenerateDefaultMatrix(int rowCount = 3, int reelCount = 3)
    {
        var matrix = new List<List<int>>();
        for (int col = 0; col < reelCount; col++)
        {
            var column = new List<int>();
            for (int row = 0; row < rowCount; row++)
            {
                column.Add(0);
            }
            matrix.Add(column);
        }
        return matrix;
    }

    private static List<WinLine> ConvertWinningLines(List<ServerWinLine> serverWinLines, List<ServerWaysWin> serverWaysWins, GameConfig gameConfig)
    {
        var winLines = new List<WinLine>();
        int reelCount = gameConfig != null ? gameConfig.reelCount : 3;

        if (serverWinLines != null && serverWinLines.Count > 0)
        {
            int index = 0;
            foreach (var line in serverWinLines)
            {
                var flatPositions = new List<int>();
                if (line.matchedPositions != null && line.matchedPositions.Count > 0)
                {
                    foreach (var pos in line.matchedPositions)
                    {
                        int flatIndex = pos.row * reelCount + pos.col;
                        flatPositions.Add(flatIndex);
                    }
                }
                else if (line.positions != null)
                {
                    if (line.positions is Newtonsoft.Json.Linq.JArray jArr)
                    {
                        foreach (var item in jArr)
                        {
                            if (item is Newtonsoft.Json.Linq.JArray subArr && subArr.Count >= 2)
                            {
                                int row = (int)subArr[0];
                                int col = (int)subArr[1];
                                flatPositions.Add(row * reelCount + col);
                            }
                            else if (item is Newtonsoft.Json.Linq.JArray subArr1 && subArr1.Count == 1)
                            {
                                flatPositions.Add((int)subArr1[0]);
                            }
                            else if (int.TryParse(item.ToString(), out int pVal))
                            {
                                flatPositions.Add(pVal);
                            }
                        }
                    }
                    else if (line.positions is List<List<int>> list2D)
                    {
                        foreach (var pair in list2D)
                        {
                            if (pair.Count >= 2)
                            {
                                int row = pair[0];
                                int col = pair[1];
                                flatPositions.Add(row * reelCount + col);
                            }
                            else if (pair.Count == 1)
                            {
                                flatPositions.Add(pair[0]);
                            }
                        }
                    }
                    else if (line.positions is List<int> list1D)
                    {
                        flatPositions.AddRange(list1D);
                    }
                }

                int effectiveLineId = line.lineIndex >= 0 ? line.lineIndex : (line.lineId >= 0 ? line.lineId : index++);
                int effectiveSymbolId = ConvertSymbolId(line.symbolId);
                double effectiveWinAmount = line.payout > 0
                    ? line.payout
                    : (line.winAmount > 0 ? line.winAmount : line.totalWin);

                winLines.Add(new WinLine
                {
                    lineId = effectiveLineId,
                    symbolId = effectiveSymbolId,
                    positions = flatPositions,
                    winAmount = effectiveWinAmount,
                    condition = !string.IsNullOrEmpty(line.symbolName)
                        ? line.symbolName
                        : (!string.IsNullOrEmpty(line.winType) ? line.winType : (!string.IsNullOrEmpty(line.symbol) ? line.symbol : $"symbol:{line.symbolId}"))
                });
            }
            return winLines;
        }

        if (serverWaysWins != null && serverWaysWins.Count > 0)
        {
            int index = 0;
            foreach (var waysWin in serverWaysWins)
            {
                var flatPositions = new List<int>();
                if (waysWin.matchedPositions != null)
                {
                    foreach (var pos in waysWin.matchedPositions)
                    {
                        int flatIndex = pos.row * reelCount + pos.col;
                        flatPositions.Add(flatIndex);
                    }
                }

                winLines.Add(new WinLine
                {
                    lineId = index++,
                    symbolId = waysWin.symbolId,
                    positions = flatPositions,
                    winAmount = waysWin.winInCash,
                    condition = !string.IsNullOrEmpty(waysWin.winType) ? waysWin.winType : $"symbol:{waysWin.symbolId}"
                });
            }
        }

        return winLines;
    }

    private static int ConvertSymbolId(object symbolId)
    {
        if (symbolId == null) return 0;
        return int.TryParse(symbolId.ToString(), out int parsedId) ? parsedId : 0;
    }

}

#endregion
