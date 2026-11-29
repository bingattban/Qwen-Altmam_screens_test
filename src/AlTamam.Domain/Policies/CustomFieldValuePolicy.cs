using System.Globalization;

namespace AlTamam.Domain.Policies;

/// <summary>Shared canonical value normalization for reviewed custom fields and their existing writer.</summary>
public static class CustomFieldValuePolicy
{
    public static bool TryCanonicalize(string? input,int kind,out string result)
    {
        result=(input??"").Trim();
        if(result.Length==0) return true; // explicit clearing of an existing value
        if(result.Length>250 || result.Any(char.IsControl)) return false;
        switch(kind)
        {
            case 1: return true;
            case 2:
                result=string.Concat(result.Select(c=>c switch
                {
                    >= '\u0660' and <= '\u0669' => (char)('0'+c-'\u0660'),
                    >= '\u06F0' and <= '\u06F9' => (char)('0'+c-'\u06F0'),
                    _ => c
                }));
                if(result.Length>64 || !System.Text.RegularExpressions.Regex.IsMatch(
                    result,@"^[+-]?[0-9]+(?:\.[0-9]+)?$",System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                    return false;
                if(!decimal.TryParse(result,NumberStyles.AllowLeadingSign|
                    NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal number))
                    return false;
                result=number.ToString("0.############################",CultureInfo.InvariantCulture);
                return true;
            case 3:
                if(!DateOnly.TryParseExact(result,"yyyy-MM-dd",CultureInfo.InvariantCulture,
                       DateTimeStyles.None,out var date))return false;
                result=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                return true;
            case 4:
                if(result is "نعم" or "true" or "TRUE" or "1") {result="نعم";return true;}
                if(result is "لا" or "false" or "FALSE" or "0") {result="لا";return true;}
                return false;
            default:return false;
        }
    }
}
