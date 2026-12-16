#:property ManagePackageVersionsCentrally=false
#:package Aspire.Hosting.AppHost@17.0.1
#:package Aspire.Hosting.Dotnet@17.0.1

var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("api", "./webapi-default.cs");

builder.Build().Run();
