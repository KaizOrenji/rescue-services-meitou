using RescueServices;
int count=0;
void Check(bool ok,string title){if(!ok) throw new Exception(title); Console.WriteLine("PASS "+title); count++;}
var settings=new RescueSettings();
Check(settings.Price==25,"default dispatch fee 25 Cats");
settings.Fee=-5; Check(settings.Price==0,"negative settings cannot create Cats");
settings.Fee=501; Check(settings.Price==500,"bounded max fee");
settings.Fee=0; Check(settings.Price==0,"free option retained");
Check(RescueDispatch.CanPay(0,0),"free dispatch without funds");
Check(RescueDispatch.CanPay(25,25),"exact funds accepted");
Check(!RescueDispatch.CanPay(24,25),"insufficient funds refused");
Check(!RescueDispatch.CanPay(100,-1),"negative payment refused");
Console.WriteLine($"{count} pure tests passed. No simulation/game invoked.");