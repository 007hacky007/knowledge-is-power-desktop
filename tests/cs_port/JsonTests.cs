using System;
using System.Collections.Generic;

static class JsonTests
{
    static int Main()
    {
        var value = new Dictionary<string, object>
        {
            { "s", "a\"b\\c\n\u00e9" }, { "i", -3 }, { "f", 1.5f }, { "d", 0.25 }, { "b", true }, { "n", null },
            { "l", new List<object> { 1L, "x", new Dictionary<string, int> { { "k", 2 } }, new int[0] } }, { "c", 'z' },
        };
        string expected = "{\"s\":\"a\\\"b\\\\c\\n\\u00e9\",\"i\":-3,\"f\":1.5,\"d\":0.25,\"b\":true,\"n\":null,"
            + "\"l\":[1,\"x\",{\"k\":2},[]],\"c\":\"z\"}";
        string got = MiniJSON.Json.Serialize(value);
        if (got != expected)
        {
            Console.WriteLine("FAIL " + got);
            return 1;
        }
        return 0;
    }
}
