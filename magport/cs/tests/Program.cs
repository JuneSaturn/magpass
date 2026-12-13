JObject m = MagPort.ParseManifest(text);
Console.WriteLine(m["pass"]["passId"]);