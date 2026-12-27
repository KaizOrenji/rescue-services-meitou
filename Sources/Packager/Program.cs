using Meitou.Data.Fcs;
if(args.Length!=1) throw new ArgumentException("Packager <staged mod directory>");
Directory.CreateDirectory(args[0]);
var path=Path.Combine(args[0],"Rescue Services.mod");
FcsWriter.WriteFile(new FcsFile{Author="Kenshi Projects",Description="Rescue Services",NextId=1},path);
if(FcsReader.ReadFile(path).Records.Count!=0) throw new InvalidDataException("Invalid empty FCS package.");
Console.WriteLine("Empty native FCS entry generated.");