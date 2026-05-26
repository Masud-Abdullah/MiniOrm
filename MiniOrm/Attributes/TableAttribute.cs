namespace MiniOrm.Attributes;  // This file defines the TableAttribute class, which is used to specify the name of the database table that a class maps to in the MiniORM framework. The attribute can be applied to classes, and it has a single property, Name, which holds the name of the table.

[AttributeUsage(AttributeTargets.Class)]  // This attribute can only be applied to classes.
public class TableAttribute : Attribute  // The TableAttribute class inherits from the base Attribute class, allowing it to be used as a custom attribute in C#.
{
    public string Name { get; } // This property holds the name of the database table that the class maps to.
    public TableAttribute(string name) => Name = name; // The constructor takes a string parameter 'name' and assigns it to the Name property. This allows users to specify the table name when applying the attribute to a class.
}

// I have added some comments after every line of code to explain what it does.
