// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using CaeGlobals;

namespace PrePoMax.Tests
{
    // Answers the message boxes of the model without showing them. A box needs a parent form whose thread runs a
    // message loop, so a form that is never shown gets a thread of its own
    public sealed class UnattendedMessageBoxes : IDisposable
    {
        // Variables                                                                                                                
        private readonly Form _previousParentForm;
        private readonly MessageBoxModeEnum _previousMode;
        private readonly Action<string> _previousOutput;
        private readonly Thread _thread;
        private readonly List<string> _messages;
        private Form _form;


        // Properties                                                                                                               
        public List<string> Messages { get { return _messages; } }


        // Constructors                                                                                                             
        public UnattendedMessageBoxes()
        {
            _previousParentForm = MessageBoxes.ParentForm;
            _previousMode = MessageBoxes.Mode;
            _previousOutput = MessageBoxes.WriteDataToOutput;
            _messages = new List<string>();
            //
            using (ManualResetEventSlim isReady = new ManualResetEventSlim())
            {
                _thread = new Thread(() =>
                {
                    _form = new Form();
                    _form.CreateControl();
                    IntPtr handle = _form.Handle;
                    isReady.Set();
                    Application.Run();
                    _form.Dispose();
                });
                _thread.IsBackground = true;
                _thread.SetApartmentState(ApartmentState.STA);
                _thread.Start();
                isReady.Wait();
            }
            //
            MessageBoxes.ParentForm = _form;
            MessageBoxes.Mode = MessageBoxModeEnum.AutoAnswer;
            MessageBoxes.WriteDataToOutput = _messages.Add;
        }


        // Methods                                                                                                                  
        public void Dispose()
        {
            _form.Invoke((System.Windows.Forms.MethodInvoker)Application.ExitThread);
            _thread.Join();
            //
            MessageBoxes.ParentForm = _previousParentForm;
            MessageBoxes.Mode = _previousMode;
            MessageBoxes.WriteDataToOutput = _previousOutput;
        }
    }
}
