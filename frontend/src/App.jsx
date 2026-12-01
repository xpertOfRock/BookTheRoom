import './App.css';
import { BrowserRouter as Router, Route, Routes } from 'react-router-dom';
import { Box, Flex } from '@chakra-ui/react';

import CreateHotelForm from './components/hotel/CreateHotelForm';
import UpdateHotelForm from './components/hotel/UpdateHotelForm';
import Hotels from './pages/Hotels/Hotels';
import HotelDetails from './pages/HotelDetails/HotelDetails';
import RoomDetails from './pages/RoomDetails/RoomDetails';
import CreateRoomForm from './components/rooms/CreateRoomForm';
import UpdateRoomForm from './components/rooms/UpdateRoomForm';
import Navbar from './components/Navbar'; 
import Home from './components/Home'; 
import Apartments from './pages/Apartments/Apartments';
import ApartmentDetails from './pages/ApartmentDetails/ApartmentDetails';
import FAQ from './components/FAQ';
import Support from './components/Support';
import Login from './components/authorization/Login';
import Register from './components/authorization/Register';
import Checkout from './pages/Checkout/Checkout';
import Success from './components/checkout/Success';
import Fail from './components/checkout/Fail';
import Profile from './pages/Profile/Profile';
import CreateApartmentForm from './components/apartment/CreateApartmentForm';
import Footer from './components/Footer';
import Chat from './pages/Chat/Chat';
import UpdateApartmentForm from './components/apartment/UpdateApartmentForm';
import Pending from './components/checkout/Pending';
import NotFound from './pages/NotFound/NotFound';
import ScrollToTop from './components/ui/ScrollToTop';

function App() {
  return (
    <Router>
      <ScrollToTop />
      <Flex direction="column" minHeight="100vh">
        {/* Navbar is sticky itself; a wrapping block element would limit the sticky area. */}
        <Navbar />

        <Box as="main" flex="1">
          <Routes>
            <Route path="/" element={<Home />} />
            <Route path="/hotels" element={<Hotels />} />
            <Route path="/hotels/:id" element={<HotelDetails />} />
            <Route path="/admin/hotels/create" element={<CreateHotelForm />} />
            <Route path="/admin/hotels/update/:id" element={<UpdateHotelForm />} />

            <Route path="/hotels/:id/room/:number" element={<RoomDetails />} />
            <Route path="/admin/hotels/:id/rooms/create" element={<CreateRoomForm />} />
            <Route path="/admin/hotels/:id/rooms/update/:number" element={<UpdateRoomForm />} />

            <Route path="/apartments" element={<Apartments />} />
            <Route path="/apartments/:id" element={<ApartmentDetails />} />
            <Route path="/apartments/create" element={<CreateApartmentForm />} />
            <Route path="/apartments/:id/update" element={<UpdateApartmentForm />}/>
            <Route path="/apartments/:id/chats/:chatId" element={<Chat />} />

            <Route path="/checkout" element={<Checkout />} />
            <Route path="/checkout/success" element={<Success />} />     
            <Route path="/checkout/fail" element={<Fail/>} />
            <Route path="/checkout/pending" element={<Pending />} />

            <Route path="/profile" element={<Profile />} />

            <Route path="/faq" element={<FAQ />} />
            <Route path="/support" element={<Support />} />
            <Route path="/login" element={<Login />} />
            <Route path="/register" element={<Register />} />
            <Route path="*" element={<NotFound />} />
          </Routes>
        </Box>

        <Box as="footer">
          <Footer />
        </Box>
      </Flex>
    </Router>
  );
}

export default App;